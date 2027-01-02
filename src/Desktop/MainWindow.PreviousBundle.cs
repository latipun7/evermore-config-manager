using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private PreviousBundle? previousBundle;

    private Func<BundleRow, bool>? Membership =>
        ReferenceEquals(Nav.SelectedItem, ExportLink) && previousBundle is { } zip
            ? MembershipFilter.SelectedIndex switch
            {
                1 => zip.Contains,
                2 => row => !zip.Contains(row),
                3 => row => row.Selected && row.Review?.Pending == true,
                4 => row => row.Review?.Status == "Changed",
                5 => row => row.Review?.Status == "New",
                6 => row => row.Review?.Approved == true,
                7 => row => row.Review?.Status == "Unchanged",
                8 => row => !row.Eligible,
                _ => null
            }
            : null;

    private void MembershipChanged(object sender, SelectionChangedEventArgs args) => RefreshList();

    private async void SelectFromZip(object sender, RoutedEventArgs args)
    {
        try
        {
            if (await PickZip("Use previous ZIP") is not { } path) return;
            var rows = selection.Rows;
            Workspace.IsEnabled = false;
            PreviousBundle zip;
            try
            {
                zip = await Task.Run(() => new PreviousBundle(new ZipSnapshotSource().Read(path), rows, path));
            }
            finally { Workspace.IsEnabled = true; }
            if (rows != selection.Rows || !ReferenceEquals(Nav.SelectedItem, ExportLink)) return;

            var name = zip.Name;
            var replace = new RadioButton { Content = "Replace current selection", IsChecked = true };
            var panel = new StackPanel { Spacing = 8 };
            void AddText(string text) => panel.Children.Add(new TextBlock
            {
                Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
            });
            AddText(name);
            AddText("Export will also save a Markdown changelog comparing this ZIP with the final bundle.");
            AddText($"{zip.EligibleCount} eligible matches · {zip.Missing.Length} missing · " +
                $"{zip.Blocked.Length} blocked · {zip.OutsideCount} outside this ZIP");
            AddText("Matches use relative paths across all mods, including hidden rows. Review changes against this ZIP before export. Applying replaces any previous corrections.");
            if (zip.EligibleCount > 0)
            {
                panel.Children.Add(replace);
                panel.Children.Add(new RadioButton { Content = "Add to current selection" });
            }
            else AddText("No eligible matches. Your selection will stay unchanged.");
            if (zip.Missing.Length > 0) AddText("Missing\n" + string.Join("\n", zip.Missing));
            if (zip.Blocked.Length > 0) AddText("Blocked · Check in Configs\n" +
                string.Join("\n", zip.Blocked.Select(row => $"{row.Path} · {row.Status}")));

            var dialog = new ContentDialog
            {
                Title = "Select from previous ZIP",
                Content = new ScrollViewer { Content = panel, MaxHeight = 400 },
                PrimaryButtonText = "Apply selection", IsPrimaryButtonEnabled = zip.EligibleCount > 0,
                CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await ShowDialog(dialog) != ContentDialogResult.Primary || rows != selection.Rows) return;
            bulkChange = true;
            try { selection.ApplyPrevious(zip, replace.IsChecked == true); }
            finally { bulkChange = false; }
            previousBundle = zip;
            RequireReview.IsChecked = true;
            ArchiveStatus.Text = "Selection applied. Bundles use checked rows and apply exclusions.";
            ReferenceName.Text = $"Previous ZIP · {name}";
            MembershipFilter.Visibility = ReferenceName.Visibility = Visibility.Visible;
            MembershipFilter.SelectedIndex = 0;
            RefreshList();
        }
        catch (Exception ex) when (ArchiveError(ex) || ex is System.Runtime.InteropServices.COMException)
        {
            ArchiveStatus.Text = "Could not load the previous ZIP. Check access and mod-folder/config.json entries.";
        }
    }
}
