using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; } = new();



    private string? detected;
    private string? active;
    private IReadOnlyList<ModConfig> items = [];
    private readonly BundleSelection selection = new();
    private ModConfig? CurrentConfig => (Configs.SelectedItem as BundleRow)?.Config;
    private bool bulkChange;
    private readonly ReviewStore reviews = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Evermore"));

    private async void LoadLocation(object sender, RoutedEventArgs args)
    {
        try
        {
            var location = await Task.Run(SteamLocations.Resolve);
            detected = location.Detected;
            ShowFolder(location.Saved);
            await ScanAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FolderStatus.Text = "Steam discovery failed. Choose a Mods folder.";
        }
        FolderActions.Visibility = Visibility.Visible;
    }

    private void ShowFolder(string? saved)
    {
        EditStatus.Text = "";
        active = saved ?? detected;
        ScanButton.IsEnabled = active != null;
        UpdateGame();
        TotalCount.Text = EligibleCount.Text = BlockedCount.Text = "—";
        items = [];
        BindScan();
        ScanStatus.Text = "Scan to check privacy flags. Ready does not guarantee privacy.";
        FolderStatus.Text = saved != null ? $"Manual selection · {saved}" :
            detected != null ? $"Steam · {detected}" : "No installation detected. Choose a Mods folder.";
    }

    private void Filter(object sender, TextChangedEventArgs args) => RefreshList();

    private void RefreshList()
    {
        if (Configs == null) return;
        Configs.ItemsSource = selection.Filter(Search.Text.Trim());
        UpdateCount();
    }

    private void BindScan()
    {
        if (baseline != null) OperationStatus.Text = "Scan updated. Compare again to refresh the changelog.";
        baseline = null;
        comparison = [];
        Diff.ItemsSource = null;

        CompareButton.IsEnabled = items.Any(i => i.Eligible);
        selection.Update(active, items);
        foreach (var row in selection.Rows)
            row.PropertyChanged += (_, _) => { if (!bulkChange) UpdateCount(); };
        BackupButton.IsEnabled = items.Any(item => item.Status != ConfigStatus.Invalid);
        RefreshList();
    }

    private void UpdateCount()
    {
        var count = selection.Selected.Count();
        var hidden = count - selection.Filter(Search.Text.Trim()).Count(row => row.Selected);
        SelectionCount.Text = $"{count} selected · {hidden} hidden";
        ExportButton.IsEnabled = count > 0;
        ChangelogButton.IsEnabled = count > 0 && baseline != null;
    }

    private void SelectVisible(object sender, RoutedEventArgs args) => SetVisible(true);
    private void ClearVisible(object sender, RoutedEventArgs args) => SetVisible(false);

    private void SetVisible(bool value)
    {
        bulkChange = true;
        try { selection.SelectVisible(Search.Text.Trim(), value); }
        finally { bulkChange = false; }
        UpdateCount();
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        var mod = CurrentConfig;
        ModTitle.Text = mod?.Name ?? "Select a mod";
        ModIdentity.Text = mod == null ? "" : $"{mod.Id}\n{mod.Path}";
        ModPrivacy.Text = mod == null
            ? "Select a row for details. Check boxes to include configs in an export."
            : $"{mod.Status} · {mod.Findings.Length} privacy findings";
        Diff.ItemsSource = comparison.FirstOrDefault(c => c.Path == mod?.Path)?.Settings;
        PreviewButton.IsEnabled = CurrentConfig is ModConfig { Status: not ConfigStatus.Invalid };
        UpdateGame();
        ReviewButton.IsEnabled = CurrentConfig is ModConfig
            { Status: ConfigStatus.Review or ConfigStatus.Sensitive or ConfigStatus.Reviewed };
    }

    private async void Preview(object sender, RoutedEventArgs args)
    {
        if (CurrentConfig is not ModConfig item) return;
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
        Workspace.IsEnabled = false;
        ScanButton.IsEnabled = ReviewButton.IsEnabled = false;
        TotalCount.Text = EligibleCount.Text = BlockedCount.Text = "—";
        items = [];
        Configs.ItemsSource = null;
        ScanStatus.Text = "Scanning configurations…";
        try
        {
            items = await Task.Run(() => ModScanner.Scan(root, reviews.Current()));
            TotalCount.Text = items.Count.ToString();
            EligibleCount.Text = items.Count(i => i.Eligible).ToString();
            BlockedCount.Text = items.Count(i => !i.Eligible).ToString();
            ScanStatus.Text = $"{items.Count} configs · {items.Count(i => !i.Eligible)} blocked. Ready does not guarantee privacy.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ScanStatus.Text = "Scan failed. Check folder access, file sizes and rules.json.";
        }
        finally
        {
            BindScan();
            ScanButton.IsEnabled = Workspace.IsEnabled = true;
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
        if (CurrentConfig is not ModConfig item) return;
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

    private async void Backup(object sender, RoutedEventArgs args) => await SaveArchive(false);
    private async void Export(object sender, RoutedEventArgs args) => await SaveArchive(true);

    private async Task SaveArchive(bool bundle)
    {
        if (active is not { } root) return;
        var scan = items;
        var selected = selection.Selected.ToArray();
        var count = bundle ? selected.Length : scan.Count(item => item.Status != ConfigStatus.Invalid);
        var warning = bundle
            ? $"{SelectionCount.Text}. Excluded keys will be removed. Included values may still be private. Check the ZIP before sharing."
            : $"Back up all {count} readable valid configs, including unchecked and sensitive values. Keep this ZIP private.";
        if (await Ask(bundle ? "Export bundle ZIP" : "Private backup", warning, "Choose destination", "")
            != ContentDialogResult.Primary) return;
        Workspace.IsEnabled = false;
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            if (folder == null) return;
            var prefix = bundle ? "Evermore-Configs" : "Evermore-Private";
            var destination = Path.Combine(folder.Path, $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmssfff}.zip");
            ArchiveStatus.Text = "Creating ZIP…";
            await Task.Run(() =>
            {
                if (bundle) ConfigArchive.Export(root, destination, selected);
                else ConfigArchive.Backup(root, destination, scan);
            });
            ArchiveStatus.Text = $"Saved {count} configs to {destination}";
        }
        catch (InvalidOperationException)
        {
            ArchiveStatus.Text = "The selection or files changed. Scan again before saving.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            ArchiveStatus.Text = "Could not save the ZIP. Rescan and check file sizes and destination access.";
        }
        finally { Workspace.IsEnabled = true; }
    }

    private async void ChooseFile(object sender, RoutedEventArgs args)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");
        var file = await picker.PickSingleFileAsync();
        if (file is not null) ViewModel.SelectFile(file.Path);
    }
}
