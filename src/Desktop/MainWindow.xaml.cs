using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow : Window
{
    private string? detected;
    private string? active;
    private IReadOnlyList<ModConfig> items = [];
    private readonly BundleSelection selection = new();
    private ModConfig? CurrentConfig => (Configs.SelectedItem as BundleRow)?.Config;
    private bool bulkChange;
    private readonly ReviewStore reviews = new(AppStorage.Root);

    private async void LoadLocation(object sender, RoutedEventArgs args)
    {
        LoadRules();
        try
        {
            var location = await Task.Run(SteamLocations.Resolve);
            detected = location.Detected;
            ShowFolder(location.Saved);
            await ScanAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowFolder(null);
            FolderStatus.Text = "Steam discovery failed. Choose a Mods folder.";
        }
        FolderActions.Visibility = Visibility.Visible;
    }

    private void ShowFolder(string? saved)
    {
        previousBundle = null;
        MembershipFilter.Visibility = ReferenceName.Visibility = Visibility.Collapsed;
        EditStatus.Text = "";
        active = saved ?? detected;
        MissingFolder.IsOpen = active == null;
        LocationTitle.Text = active == null ? "No active Mods folder" : saved == null ? "Mods folder · Steam" : "Mods folder · Manual";
        HomeFolder.Text = active ?? "";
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

    private readonly BundleSelection archiveRows = new();
    private bool Comparing => ReferenceEquals(Nav.SelectedItem, CompareLink);
    private BundleSelection VisibleSelection => Comparing && currentZip != null ? archiveRows : selection;
    private string[] statuses = [];
    private string[] ComparisonFilter => Comparing && baseline != null ? statuses : [];
    private CheckBox[] StatusChoices => [ChangedFilter, NewFilter, RemovedFilter, UnchangedFilter];

    private void FilterComparison(object sender, RoutedEventArgs args)
    {
        statuses = StatusChoices.Where(c => c.IsChecked == true).Select(c => (string)c.Content).ToArray();
        FilterLabel.Text = statuses.Length switch
        {
            0 => "All mods",
            <= 2 => string.Join(" + ", statuses),
            _ => $"{statuses.Length} statuses"
        };
        RefreshList();
    }

    private void ResetFilters()
    {
        foreach (var choice in StatusChoices) choice.IsChecked = false;
        statuses = [];
        FilterLabel.Text = "All mods";
    }

    private void ClearFilters(object sender, RoutedEventArgs args)
    {
        ResetFilters();
        RefreshList();
    }

    private void UpdateClearZipButtons()
    {
        ClearCompareZipButton.Visibility = Comparing && baseline != null ? Visibility.Visible : Visibility.Collapsed;
        ClearExportZipButton.Visibility = ReferenceEquals(Nav.SelectedItem, ExportLink) && previousBundle != null
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshList()
    {
        if (Configs == null) return;
        UpdateClearZipButtons();
        var previous = Configs.SelectedItem as BundleRow;
        var visible = VisibleSelection.Filter(Search.Text.Trim(), ComparisonFilter, Membership);
        Configs.ItemsSource = visible;
        if (previous != null && visible.Contains(previous)) Configs.SelectedItem = previous;
        else if (ComparisonFilter.Length != 0) Configs.SelectedItem = visible.FirstOrDefault();
        if (ComparisonDetails.Visibility == Visibility.Visible) UpdateDiff();
        UpdateCount();
    }

    private void ResetComparison(bool scanUpdated)
    {
        CompareStatus.Text = scanUpdated && baseline != null ? "Scan updated. Compare again to refresh the changelog."
            : "Compare a ZIP with active mods, or choose two ZIPs in order: previous, then current.";
        baseline = null;
        StatusFilter.IsEnabled = false;
        RemovedFilter.Visibility = Visibility.Collapsed;
        currentZip = null;
        archiveRows.LoadComparison([]);
        ResetFilters();
        comparison = [];
        UpdateDiff();
    }

    private void BindScan()
    {
        ResetComparison(scanUpdated: true);
        var results = items.SelectMany(item => item.Findings.Select(f =>
            $"{item.Name} · {f.Path} — {f.Reason} · {DecisionLabel(f)}")).ToArray();
        PrivacySummary.Text = $"Scan results · {results.Length} privacy findings";
        PrivacyResults.ItemsSource = results;

        CompareButton.IsEnabled = items.Any(i => i.Eligible);
        SelectZipButton.IsEnabled = items.Count > 0;
        selection.Update(active, items, previousBundle?.Snapshot);
        if (previousBundle != null)
        {
            previousBundle = new PreviousBundle(previousBundle.Snapshot, selection.Rows, previousBundle.Name);
            ArchiveStatus.Text = "Scan updated. Check changed configs again.";
        }
        foreach (var row in selection.Rows)
        {
            row.SetDisplay(ReferenceEquals(Nav.SelectedItem, CompareLink) || ReferenceEquals(Nav.SelectedItem, ExportLink), ReferenceEquals(Nav.SelectedItem, CompareLink));
            row.PropertyChanged += (_, e) => { if (!bulkChange && e.PropertyName == nameof(BundleRow.Selected)) UpdateCount(); };
        }
        BackupButton.IsEnabled = items.Any(item => item.Status != ConfigStatus.Invalid);
        RefreshList();
    }

    private void UpdateCount()
    {
        var count = VisibleSelection.SelectedPaths.Count();
        var hidden = count - VisibleSelection.Filter(Search.Text.Trim(), ComparisonFilter, Membership).Count(row => row.Selected);
        SelectionCount.Text = $"{Configs.Items.Count} shown · {count} selected · {hidden} hidden";
        UpdateBundlePreview();
        ExportButton.IsEnabled = selection.Selected.Any() && !ReviewBlocked;
        ChangelogButton.IsEnabled = count > 0 && baseline != null;
    }

    private void SelectVisible(object sender, RoutedEventArgs args) => SetVisible(true);
    private void ClearVisible(object sender, RoutedEventArgs args) => SetVisible(false);

    private void SetVisible(bool value)
    {
        bulkChange = true;
        try { VisibleSelection.SelectVisible(Search.Text.Trim(), value, ComparisonFilter, Membership); }
        finally { bulkChange = false; }
        UpdateCount();
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        var mod = CurrentConfig;
        ModTitle.Text = mod?.Name ?? "Select a mod";
        ModIdentity.Text = mod == null ? "" : $"{mod.Id}\n{mod.Path}";
        ModPrivacy.Text = mod == null
            ? "Select a mod to inspect its settings and privacy findings."
            : $"{mod.Status} · {mod.Findings.Length} privacy findings · {mod.Findings.Count(f => f.Decision == Decision.Pending)} pending";
        ShowFindings(mod);
        UpdateDiff();
        UpdateBundlePreview();
        ExportScroll.ChangeView(null, 0, null, true);
        PreviewButton.IsEnabled = CurrentConfig is ModConfig { Status: not ConfigStatus.Invalid };
        UpdateGame();
        ReviewButton.IsEnabled = CurrentConfig is ModConfig
            { Status: ConfigStatus.Review or ConfigStatus.Sensitive or ConfigStatus.Reviewed };
    }

    private async void Preview(object sender, RoutedEventArgs args)
    {
        if (CurrentConfig is not ModConfig item) return;
        using var reader = new StreamReader(new MemoryStream(item.OriginalBytes()));
        var preview = JsonView(reader.ReadToEnd(), true);
        await ShowDialog(new ContentDialog
        {
            Title = "Original JSON · May contain private values",
            Content = preview, CloseButtonText = "Close"
        });
    }

    private async void Scan(object sender, RoutedEventArgs args) => await ScanAsync();

    private async Task ScanAsync()
    {
        if (active is not { } root) return;
        var selectedPath = ReferenceEquals(Nav.SelectedItem, ConfigLink) ? CurrentConfig?.Path : null;
        var findingPath = SelectedFinding?.Path;
        Workspace.IsEnabled = false;
        ScanButton.IsEnabled = ReviewButton.IsEnabled = false;
        TotalCount.Text = EligibleCount.Text = BlockedCount.Text = "—";
        items = [];
        Configs.ItemsSource = null;
        ScanStatus.Text = "Scanning configurations…";
        try
        {
            var rules = ExportRules.Load(RulePath);
            items = await Task.Run(() => ModScanner.Scan(root, reviews.Current(), exclusions: rules.Compile()));
            appliedRules = rules;
            TotalCount.Text = items.Count.ToString();
            EligibleCount.Text = items.Count(i => i.Eligible).ToString();
            BlockedCount.Text = items.Count(i => !i.Eligible).ToString();
            ScanStatus.Text = $"Last scan {DateTime.Now:t} · Review private values before sharing.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ScanStatus.Text = "Scan failed. Check folder access, file sizes and privacy rules.";
        }
        finally
        {
            BindScan();
            if (selectedPath != null && ReferenceEquals(Nav.SelectedItem, ConfigLink))
            {
                Configs.SelectedItem = Configs.Items.OfType<BundleRow>().FirstOrDefault(row => row.Path == selectedPath);
                if (findingPath != null && FindingChoice.Items.Contains(findingPath)) FindingChoice.SelectedItem = findingPath;
            }
            ScanButton.IsEnabled = Workspace.IsEnabled = true;
        }
    }

    private Task<ContentDialogResult> Ask(string title, string text, string primary, string secondary)
    {
        var dialog = new ContentDialog
        {
            Title = title, Content = text,
            PrimaryButtonText = primary, SecondaryButtonText = secondary, CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        return ShowDialog(dialog);
    }

    private async void Review(object sender, RoutedEventArgs args)
    {
        if (CurrentConfig is { } item) await ReviewFindings(item, item.Findings);
    }

    private async Task ReviewFindings(ModConfig item, IEnumerable<Finding> findings)
    {
        var edits = new Dictionary<string, Decision>();
        var confirmed = false;
        foreach (var finding in findings)
        {
            var choice = await Ask("Review key",
                $"{item.Name}\n{finding.Path}\n{finding.Reason}\nCurrent: {finding.Decision}\n\nExclude removes this key from public exports.",
                "Exclude", "Include");
            if (choice == ContentDialogResult.None) return;
            var decision = choice == ContentDialogResult.Primary ? Decision.Exclude : Decision.Include;
            if (decision == Decision.Include && finding.RequiresConfirmation)
            {
                if (await Ask("Include private data?", $"Public exports will contain the original value of {finding.Path}. This may expose personal data or credentials.",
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

    private async void SaveFolder(string? path)
    {
        try
        {
            SteamLocations.Discovery.Save(path);
            ShowFolder(path);
            await ScanAsync();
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
        if (bundle && ReviewBlocked) return;
        var reference = bundle ? previousBundle : null;
        var reviews = reference != null ? selection.Rows.Where(r => r.Selected)
            .ToDictionary(r => r.Config!, r => r.Review!) : null;
        bool requireReview = RequireReview.IsChecked == true;
        var count = bundle ? selected.Length : scan.Count(item => item.Status != ConfigStatus.Invalid);
        var warning = bundle
            ? $"{SelectionCount.Text}. {BundleSummary.Text}. Excluded keys will be removed. Included values may still be private. Check the ZIP before sharing."
            : $"Back up all {count} readable valid configs, including unchecked and sensitive values. Keep this ZIP private.";
        Workspace.IsEnabled = false;
        try
        {
            var destination = await ChooseOutput(bundle ? "Export bundle ZIP" : "Private backup",
                warning, bundle ? OutputName.Bundle : OutputName.Backup, reference != null);
            if (destination == null) return;
            ArchiveStatus.Text = "Creating ZIP…";
            var result = await Task.Run(() =>
            {
                if (bundle)
                {
                    var current = ExportRules.Load(RulePath);
                    if (!current.Keys.SequenceEqual(appliedRules.Keys) || !current.Values.SequenceEqual(appliedRules.Values))
                        throw new InvalidOperationException("Export rules changed.");
                    var log = reference == null ? null : new BundleChangelog(reference, current.Compile());
                    return ConfigArchive.Export(root, destination, selected, reviews, requireReview, log);
                }
                ConfigArchive.Backup(root, destination, scan);
                return ChangelogResult.NotRequested;
            });
            ArchiveStatus.Text = bundle ? "Review the ZIP before sharing." : "Private backup contains original values.";
            var message = result switch
            {
                ChangelogResult.Saved => $"Review both files before sharing. Changelog saved as {Path.GetFileName(BundleChangelog.PathFor(destination))}\n",
                ChangelogResult.Unreadable => "ZIP saved without a changelog. A configuration could not be compared.\n",
                ChangelogResult.WriteFailed => "ZIP saved without a changelog. Check folder access or use ZIP vs ZIP in Compare.\n",
                _ => ""
            };
            ShowOutput(bundle ? ExportLink : ArchiveLink, destination, $"{message}Saved {count} configs");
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

    private string RulePath => Path.Combine(Path.GetDirectoryName(appearanceFile)!, "export-exclusions.json");
    private ExportRules appliedRules = new([], []);

    private void LoadRules()
    {
        try
        {
            var rules = ExportRules.Load(RulePath);
            PrivateKeys.Text = string.Join(Environment.NewLine, rules.Keys);
            PrivateValues.Text = string.Join(Environment.NewLine, rules.Values);
        }
        catch (Exception ex) when (ArchiveError(ex))
        {
            RuleStatus.Text = "Could not load privacy rules. Check export-exclusions.json before replacing it.";
        }
    }

    private async void SaveRules(object sender, RoutedEventArgs args)
    {
        static string[] Lines(string text) => text.Split(['\r', '\n'], StringSplitOptions.TrimEntries |
            StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        try
        {
            new ExportRules(Lines(PrivateKeys.Text), Lines(PrivateValues.Text)).Save(RulePath);
            RuleStatus.Text = "Privacy rules saved.";
            await ScanAsync();
        }
        catch (Exception ex) when (ArchiveError(ex))
        {
            RuleStatus.Text = "Could not save rules. Check folder access and use up to 500 entries of 512 characters each.";
        }
    }
}
