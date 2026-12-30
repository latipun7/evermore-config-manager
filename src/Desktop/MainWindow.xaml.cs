using Evermore.ConfigManager.Core;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; } = new();

    public MainWindow() => InitializeComponent();

    private async void ChooseFile(object sender, RoutedEventArgs args)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");
        var file = await picker.PickSingleFileAsync();
        if (file is not null) ViewModel.SelectFile(file.Path);
    }
}
