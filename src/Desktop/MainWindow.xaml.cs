using Evermore.ConfigManager.Core;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; } = new();

    public MainWindow() => InitializeComponent();

    private string? detected;

    private async void LoadLocation(object sender, RoutedEventArgs args)
    {
        try
        {
            var location = await Task.Run(SteamLocations.Resolve);
            detected = location.Detected;
            ShowFolder(location.Saved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FolderStatus.Text = "Steam discovery failed. Choose a Mods folder.";
        }
        FolderActions.Visibility = Visibility.Visible;
    }

    private void ShowFolder(string? saved)
    {
        FolderStatus.Text = saved != null ? $"Manual selection · {saved}" :
            detected != null ? $"Steam · {detected}" : "No installation detected. Choose a Mods folder.";
    }

    private void SaveFolder(string? path)
    {
        try
        {
            SteamLocations.Discovery.Save(path);
            ShowFolder(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            FolderStatus.Text = "Could not save the selection. Choose an accessible local folder.";
        }
    }

    private async void ChooseMods(object sender, RoutedEventArgs args)
    {
        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        if (folder != null) SaveFolder(folder.Path);
    }

    private void UseSteam(object sender, RoutedEventArgs args) => SaveFolder(null);

    private async void ChooseFile(object sender, RoutedEventArgs args)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");
        var file = await picker.PickSingleFileAsync();
        if (file is not null) ViewModel.SelectFile(file.Path);
    }
}
