using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; } = new();

    public MainWindow() => InitializeComponent();

    private string? detected;
    private string? active;
    private IReadOnlyList<ModConfig> items = [];
    private readonly ReviewStore reviews = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Evermore"));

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
        active = saved ?? detected;
        ScanButton.IsEnabled = active != null;
        items = [];
        Configs.ItemsSource = items;
        ScanStatus.Text = "Scan to check privacy flags. Ready does not guarantee privacy.";
        FolderStatus.Text = saved != null ? $"Manual selection · {saved}" :
            detected != null ? $"Steam · {detected}" : "No installation detected. Choose a Mods folder.";
    }

    private void Filter(object sender, TextChangedEventArgs args) => RefreshList();

    private void RefreshList()
    {
        if (Configs == null) return;
        var query = Search.Text.Trim();
        Configs.ItemsSource = items.Where(item =>
            item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Id?.Contains(query, StringComparison.OrdinalIgnoreCase) == true).ToArray();
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        PreviewButton.IsEnabled = Configs.SelectedItem is ModConfig { Status: not ConfigStatus.Invalid };
        ReviewButton.IsEnabled = Configs.SelectedItem is ModConfig
            { Status: ConfigStatus.Review or ConfigStatus.Sensitive or ConfigStatus.Reviewed };
    }

    private async void Preview(object sender, RoutedEventArgs args)
    {
        if (Configs.SelectedItem is not ModConfig item) return;
        using var reader = new StreamReader(new MemoryStream(item.OriginalBytes()));
        var preview = new TextBox
        {
            Text = reader.ReadToEnd(), IsReadOnly = true, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, MaxHeight = 360
        };
        ScrollViewer.SetVerticalScrollBarVisibility(preview, ScrollBarVisibility.Auto);
        await new ContentDialog
        {
            XamlRoot = Content.XamlRoot, Title = "Original JSON · May contain private values",
            Content = preview, CloseButtonText = "Close"
        }.ShowAsync();
    }

    private async void Scan(object sender, RoutedEventArgs args) => await ScanAsync();

    private async Task ScanAsync()
    {
        if (active is not { } root) return;
        FolderActions.Visibility = Visibility.Collapsed;
        ScanButton.IsEnabled = ReviewButton.IsEnabled = false;
        items = [];
        Configs.ItemsSource = items;
        ScanStatus.Text = "Scanning configurations…";
        try
        {
            items = await Task.Run(() => ModScanner.Scan(root, reviews.Current()));
            RefreshList();
            ScanStatus.Text = $"{items.Count} configs · {items.Count(i => !i.Eligible)} blocked. Ready does not guarantee privacy.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ScanStatus.Text = "Scan failed. Check folder access, file sizes and rules.json.";
        }
        finally
        {
            ScanButton.IsEnabled = true;
            FolderActions.Visibility = Visibility.Visible;
        }
    }

    private Task<ContentDialogResult> Ask(string title, string text, string primary, string secondary)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot, Title = title, Content = text,
            PrimaryButtonText = primary, SecondaryButtonText = secondary, CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        return dialog.ShowAsync().AsTask();
    }

    private async void Review(object sender, RoutedEventArgs args)
    {
        if (Configs.SelectedItem is not ModConfig item) return;
        var edits = new Dictionary<string, Decision>();
        var confirmed = false;
        foreach (var finding in item.Findings)
        {
            var choice = await Ask("Review key",
                $"{item.Name}\n{finding.Path}\n{finding.Reason}\nCurrent: {finding.Decision}\n\nExclude removes this key from public exports.",
                "Exclude", "Include");
            if (choice == ContentDialogResult.None) return;
            var decision = choice == ContentDialogResult.Primary ? Decision.Exclude : Decision.Include;
            if (decision == Decision.Include && finding.Sensitive)
            {
                if (await Ask("Sensitive key", "Including this value could expose a credential. Continue?",
                    "Include anyway", "") != ContentDialogResult.Primary) return;
                confirmed = true;
            }
            edits[finding.Fingerprint] = decision;
        }
        var save = await Ask("Remember decisions?",
            "Remember applies these choices to unchanged values. Session only clears saved choices for these keys.",
            "Remember", "Session only");
        if (save == ContentDialogResult.None) return;
        try
        {
            reviews.Apply(item, edits, save == ContentDialogResult.Primary, confirmed);
            await ScanAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ScanStatus.Text = "Could not save review decisions. Check access to the settings folder.";
        }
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
