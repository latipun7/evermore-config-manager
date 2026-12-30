using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private string? baseline;
    private IReadOnlyList<ModChange> comparison = [];
    private CancellationTokenSource? restoreCancellation;

    private async Task<string?> PickZip()
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add(".zip");
        return (await picker.PickSingleFileAsync())?.Path;
    }

    private static bool ArchiveError(Exception ex) => ex is IOException or InvalidDataException
        or UnauthorizedAccessException or InvalidOperationException or ArgumentException or NotSupportedException;

    private async void CompareZip(object sender, RoutedEventArgs args)
    {
        try
        {
            if (await PickZip() is not { } path) return;
            await ScanAsync();
            if (items.Count == 0) return;
            Workspace.IsEnabled = false;
            comparison = await Task.Run(() => Changelog.Compare(items, new ZipSnapshotSource().Read(path)));
            baseline = path;
            var lookup = comparison.ToDictionary(c => c.Path);
            foreach (var row in selection.Rows)
                if (lookup.TryGetValue(row.Config.Path, out var change))
                    row.Comparison = change.Status;
            RefreshList();
            OperationStatus.Text = $"{Path.GetFileName(path)} · " +
                string.Join(" · ", comparison.GroupBy(r => r.Status).Select(g => $"{g.Key} {g.Count()}")) +
                "\nCheck rows to save a changelog. Masked values can hide changes.";
        }
        catch (Exception ex) when (ArchiveError(ex))
        {
            OperationStatus.Text = "Comparison failed. Check the ZIP and matching JSON files.";
        }
        finally { Workspace.IsEnabled = true; }
    }

    private async void SaveChangelog(object sender, RoutedEventArgs args)
    {
        if (baseline is not { } path) return;
        var selected = selection.Selected.ToArray();
        if (selected.Length == 0) return;
        Workspace.IsEnabled = false;
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            if (await picker.PickSingleFolderAsync() is not { } folder) return;
            var file = Path.Combine(folder.Path, $"Evermore-changes-{DateTime.Now:yyyyMMdd-HHmmssfff}.md");
            await Task.Run(() =>
            {
                var text = Changelog.Markdown(path, comparison, selected);
                using var writer = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write));
                writer.Write(text);
            });
            OperationStatus.Text = $"Saved {file}. Inspect unmasked values before sharing.";
        }
        catch (Exception ex) when (ArchiveError(ex)) { OperationStatus.Text = "Could not save the changelog."; }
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
