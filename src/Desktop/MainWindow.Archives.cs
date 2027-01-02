using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private string? baseline;
    private string? currentZip;
    private readonly Dictionary<NavigationViewItem, (string File, string Message)> outputs = new();

    private void ShowOutput(NavigationViewItem page, string path, string message)
    {
        outputs[page] = (path, message);
        if (ReferenceEquals(Nav.SelectedItem, page)) DisplayOutput(page);
    }

    private void DisplayOutput(NavigationViewItem page)
    {
        var found = outputs.TryGetValue(page, out var result);
        OutputActions.Visibility = found ? Visibility.Visible : Visibility.Collapsed;
        OutputPath.Text = found ? $"{result.Message} · {result.File}" : "";
    }

    private async void OpenOutput(object sender, RoutedEventArgs args)
    {
        if (Nav.SelectedItem is not NavigationViewItem page || !outputs.TryGetValue(page, out var result)) return;
        try
        {
            var launched = ((Button)sender).Tag is "Folder"
                ? await Windows.System.Launcher.LaunchFolderAsync(await Windows.Storage.StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(result.File)!))
                : await Windows.System.Launcher.LaunchFileAsync(await Windows.Storage.StorageFile.GetFileFromPathAsync(result.File));
            if (launched) return;
        }
        catch (Exception ex) when (ArchiveError(ex) || ex is System.Runtime.InteropServices.COMException) { }
        OutputPath.Text = $"Could not open the saved result. Check the location: {result.File}";
    }
    private IReadOnlyList<ModChange> comparison = [];
    private CancellationTokenSource? restoreCancellation;

    private async Task<string?> PickZip(string label = "Open ZIP")
    {
        var picker = new FileOpenPicker { CommitButtonText = label };
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add(".zip");
        return (await picker.PickSingleFileAsync())?.Path;
    }

    private static bool ArchiveError(Exception ex) => ex is IOException or InvalidDataException
        or UnauthorizedAccessException or InvalidOperationException or ArgumentException or NotSupportedException;

    private void ToggleBundleRow(object sender, RoutedEventArgs args)
    {
        if (Configs.SelectedItem is not BundleRow row) return;
        if (row.Eligible) row.Selected = !row.Selected;
        else Nav.SelectedItem = ConfigLink;
    }

    private void UpdateBundlePreview()
    {
        if (ExportDetails.Visibility != Visibility.Visible) return;
        var selected = selection.Selected.ToArray();
        int exclusions = selected.Sum(m => m.Findings.Count(f => f.Decision == Decision.Exclude));
        BundleSummary.Text = $"{selected.Length} configs selected · {exclusions} excluded keys";
        var row = Configs.SelectedItem as BundleRow;
        RenderReview();
        var mod = row?.Config;
        ExportMod.Text = mod?.Name ?? "Select a mod";
        ExportPath.Text = mod?.Path ?? "";
        ExportRowAction.Visibility = mod == null ? Visibility.Collapsed : Visibility.Visible;
        if (mod == null)
        {
            ExportState.Text = "Check mods to include them in the ZIP. Select a row to inspect its export rules.";
            ExportPrivacy.Text = "Only checked configs are exported. Review the ZIP before sharing.";
            return;
        }

        bool included = row!.Selected;
        ExportRowAction.Content = !mod.Eligible ? "Open in Configs" : included ? "Remove from bundle" : "Add to bundle";
        ExportState.Text = mod.Status switch
        {
            ConfigStatus.Invalid => "Blocked · Invalid config or manifest.",
            ConfigStatus.Duplicate => "Blocked · Duplicate mod ID.",
            ConfigStatus.Sensitive or ConfigStatus.Review => "Blocked · Review pending keys in Configs.",
            _ => included ? "Included in this bundle" : "Eligible · Not selected"
        };
        var paths = mod.Findings.Select(f => $"{f.Decision switch
            {
                Decision.Include => "Allowed by review",
                Decision.Exclude => "Excluded by review",
                _ => "Pending review"
            }} · {f.Path} · {f.Reason}");
        ExportPrivacy.Text = string.Join("\n", paths.DefaultIfEmpty("No privacy findings. Check the file before sharing."));
    }

    private void UpdateDiff()
    {
        if (ComparisonDetails.Visibility != Visibility.Visible) return;
        var mod = Configs.SelectedItem as BundleRow;
        var change = comparison.FirstOrDefault(c => c.Path == mod?.Path);
        DiffTitle.Text = mod?.Name ?? "Setting changes";
        ToolTipService.SetToolTip(DiffTitle, mod?.Path);
        DiffSummary.Text = baseline == null ? "Previous ZIP → Current settings"
            : $"{Path.GetFileName(baseline)} → {(currentZip == null ? "Active mods" : Path.GetFileName(currentZip))}";
        DiffHint.Text = (mod, change) switch
        {
            ({ Eligible: false }, _) => "This config is unavailable for comparison. Check its status in Configs.",
            _ when baseline == null => "Choose ZIP vs active mods or select two ZIPs, previous first.",
            (null, _) when Configs.Items.Count == 0 => "No matching mods. Try another filter or search.",
            (null, _) => "Select a mod to view its changes.",
            (_, { IsRemoved: true }) => "Removed config. This path exists only in the previous ZIP.",
            (_, { IsNew: true }) => "New config. The ZIP has no matching file at this path.",
            (_, { Settings.Count: 0 }) => "No visible differences. Private values may be masked.",
            (_, null) => "No comparison available for this mod.",
            _ => ""
        };
        bool hasChanges = change is { Settings.Count: > 0 };
        DiffEmpty.Visibility = hasChanges ? Visibility.Collapsed : Visibility.Visible;
        Diff.Visibility = hasChanges ? Visibility.Visible : Visibility.Collapsed;
        Diff.ItemsSource = change?.Settings;
        if (hasChanges)
        {
            DiffSummary.Text += $" · {change!.Settings.Count} changed";
            Diff.ScrollIntoView(change.Settings[0], ScrollIntoViewAlignment.Leading);
        }
    }

    private void ClearZip(object sender, RoutedEventArgs args)
    {
        bool compare = Comparing;
        Configs.SelectedItem = null;
        if (compare)
        {
            ResetComparison(scanUpdated: false);
            outputs.Remove(CompareLink);
            DisplayOutput(CompareLink);
        }
        else
        {
            previousBundle = null;
            ReferenceName.Text = "";
            MembershipFilter.Visibility = ReferenceName.Visibility = Visibility.Collapsed;
            MembershipFilter.SelectedIndex = 0;
            RequireReview.IsChecked = true;
            ArchiveStatus.Text = "Bundles use checked rows and apply exclusions.";
        }
        bulkChange = true;
        try
        {
            foreach (var row in selection.Rows)
            {
                row.Selected = false;
                if (compare) row.Comparison = null;
                else row.Review = null;
                row.SetDisplay(true, compare);
            }
        }
        finally { bulkChange = false; }
        Search.Text = "";
        RefreshList();
    }

    private async void CompareZip(object sender, RoutedEventArgs args)
    {
        try
        {
            if (await PickZip() is not { } path) return;
            await ScanAsync();
            if (items.Count == 0) return;
            Workspace.IsEnabled = false;
            comparison = await Task.Run(() => Changelog.Compare(items, new ZipSnapshotSource().Read(path)));
            PresentComparison(path, null);
        }
        catch (Exception ex) when (ArchiveError(ex))
        {
            CompareStatus.Text = "Comparison failed. Check the ZIP and matching JSON files.";
        }
        finally { Workspace.IsEnabled = true; }
    }

    private async void CompareArchives(object sender, RoutedEventArgs args)
    {
        var previousStatus = CompareStatus.Text;
        try
        {
            Workspace.IsEnabled = false;
            CompareStatus.Text = "Step 1 of 2 · Choose the previous ZIP.";
            var previous = await PickZip("Use previous ZIP");
            if (previous == null) { CompareStatus.Text = previousStatus; return; }
            CompareStatus.Text = $"Step 2 of 2 · Previous: {Path.GetFileName(previous)}. Choose the current ZIP.";
            var current = await PickZip("Use current ZIP");
            if (current == null) { CompareStatus.Text = previousStatus; return; }
            CompareStatus.Text = "Comparing archives…";
            comparison = await Task.Run(() =>
            {
                var source = new ZipSnapshotSource();
                return Changelog.CompareArchives(source.Read(previous), source.Read(current), ExportRules.Load(RulePath).Compile());
            });
            archiveRows.LoadComparison(comparison);
            foreach (var row in archiveRows.Rows)
                row.PropertyChanged += (_, e) => { if (!bulkChange && e.PropertyName == nameof(BundleRow.Selected)) UpdateCount(); };
            PresentComparison(previous, current);
        }
        catch (Exception ex) when (ArchiveError(ex))
        {
            CompareStatus.Text = "Could not compare the two ZIPs. Check archive paths, JSON and privacy rules.\n" + previousStatus;
        }
        finally { Workspace.IsEnabled = true; }
    }

    private void PresentComparison(string previous, string? current)
    {
        outputs.Remove(CompareLink);
        DisplayOutput(CompareLink);
        baseline = previous;
        currentZip = current;
        ResetFilters();
        RemovedFilter.Visibility = current == null ? Visibility.Collapsed : Visibility.Visible;
        StatusFilter.IsEnabled = true;
        if (current == null)
        {
            var lookup = comparison.ToDictionary(c => c.Path);
            foreach (var row in selection.Rows)
                if (lookup.TryGetValue(row.Path, out var change)) row.Comparison = change.Status;
        }
        RefreshList();
        var visible = Configs.Items.Cast<BundleRow>().ToArray();
        Configs.SelectedItem = visible.FirstOrDefault(row => row.Comparison == "Changed")
            ?? visible.FirstOrDefault(row => row.Comparison is "New" or "Removed")
            ?? visible.FirstOrDefault(row => row.Comparison != null);
        if (Configs.SelectedItem != null) Configs.ScrollIntoView(Configs.SelectedItem);
        UpdateDiff();
        CompareStatus.Text = $"{Path.GetFileName(previous)} → {(current == null ? "Active mods" : Path.GetFileName(current))} · " +
            string.Join(" · ", comparison.GroupBy(r => r.Status).Select(g => $"{g.Key} {g.Count()}")) +
            "\nCheck rows to save a changelog. Masked values can hide changes.";
    }

    private async Task<string?> ChooseOutput(string title, string warning, OutputName format, bool includeChangelog = false)
    {
        var time = DateTime.Now;
        var input = new TextBox { Header = "File name (optional)", PlaceholderText = "Use timestamp" };
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(input);
        content.Children.Add(preview);
        var dialog = new ContentDialog
        {
            Title = title, Content = content, PrimaryButtonText = "Choose destination",
            CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
        };
        void UpdatePreview()
        {
            var name = format.Resolve(input.Text, time);
            dialog.IsPrimaryButtonEnabled = name != null;
            preview.Text = name == null ? "Enter a valid Windows file name without a folder path." : $"Save as {name}";
            if (includeChangelog && name != null)
            {
                var log = BundleChangelog.PathFor(name);
                dialog.IsPrimaryButtonEnabled = log.Length <= 255;
                preview.Text += dialog.IsPrimaryButtonEnabled ? $"\nChangelog: {log}" : "\nShorten the name to fit the changelog filename.";
            }
        }
        input.TextChanged += (_, _) => UpdatePreview();
        UpdatePreview();
        if (await ShowDialog(dialog) != ContentDialogResult.Primary) return null;
        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");
        if (await picker.PickSingleFolderAsync() is not { } folder) return null;
        var path = Path.Combine(folder.Path, format.Resolve(input.Text, time)!);
        static bool Exists(string file) => File.Exists(file) || Directory.Exists(file);
        var conflict = Exists(path) ? path : includeChangelog && Exists(BundleChangelog.PathFor(path))
            ? BundleChangelog.PathFor(path) : null;
        if (conflict == null) return path;
        await Ask("Name already in use", $"{Path.GetFileName(conflict)} already exists. Choose another name or folder.", "OK", "");
        return null;
    }

    private async void SaveChangelog(object sender, RoutedEventArgs args)
    {
        if (baseline is not { } path) return;
        var selected = VisibleSelection.SelectedPaths.ToArray();
        if (selected.Length == 0) return;
        Workspace.IsEnabled = false;
        try
        {
            var file = await ChooseOutput("Save changelog", "Save checked changes as Markdown. Review before sharing.", OutputName.Changelog);
            if (file == null) return;
            await Task.Run(() =>
            {
                var text = Changelog.Markdown(path, currentZip, comparison, selected);
                using var writer = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write));
                writer.Write(text);
            });
            ShowOutput(CompareLink, file, "Changelog saved · Review before sharing");
        }
        catch (Exception ex) when (ArchiveError(ex)) { CompareStatus.Text = "Could not save the changelog."; }
        finally { Workspace.IsEnabled = true; }
    }

    private void StopRestore(object sender, RoutedEventArgs args) => restoreCancellation?.Cancel();

    private async void RestoreZip(object sender, RoutedEventArgs args)
    {
        if (active is not { } root) return;
        RestorePlan? plan = null;
        var attempted = false;
        try
        {
            if (await PickZip() is not { } path) return;
            Workspace.IsEnabled = false;
            OperationStatus.Text = "Checking restore targets…";
            plan = await Task.Run(() => RestorePlan.Prepare(root, path, () => SteamLocations.Resolve().Detected));
            if (plan.Count == 0)
            {
                OperationStatus.Text = "No matching configurations need replacement.";
                return;
            }
            var summary = $"Close the game. Only restore a trusted ZIP.\n\nReplace {plan.Count} files in {root} from {Path.GetFileName(path)}? " +
                "Checkboxes are ignored. Sensitive values and linked Vortex staging files can change.\n\n" +
                string.Join("\n", plan.Paths.Take(6)) + (plan.Count > 6 ? "\n…" : "") +
                $"\n\nPrivate backup before writing:\n{plan.BackupPath}";
            if (await Ask("Restore configurations?", summary, "Restore files", "") != ContentDialogResult.Primary)
            {
                OperationStatus.Text = "Restore canceled. No files changed.";
                return;
            }
            attempted = true;
            baseline = null;
            ChangelogButton.IsEnabled = false;
            using var cancellation = new CancellationTokenSource();
            restoreCancellation = cancellation;
            CancelRestore.Visibility = Visibility.Visible;
            OperationStatus.Text = "Verifying backup and restoring files…";
            await Task.Run(() => plan.Execute(cancellation.Token));
            OperationStatus.Text = $"Restored {plan.Completed} files. Private backup: {plan.BackupPath}";
        }
        catch (Exception ex) when (ArchiveError(ex) || ex is OperationCanceledException)
        {
            OperationStatus.Text = plan?.BackupVerified == true
                ? $"Stopped after {plan.Completed} of {plan.Count}. Inspect {plan.JournalPath}. Private backup: {plan.BackupPath}"
                : "No configs written. Check the ZIP, file access and backup location. Linked configs require Steam discovery.";
        }
        finally
        {
            restoreCancellation = null;
            CancelRestore.Visibility = Visibility.Collapsed;
            if (attempted) await ScanAsync();
            Workspace.IsEnabled = true;
        }
    }
}
