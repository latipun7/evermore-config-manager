using Evermore.ConfigManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private IEnumerable<BundleRow> PendingRows => selection.Rows.Where(r => r.Selected && r.Review?.Pending == true);
    private bool ReviewBlocked => previousBundle != null && RequireReview.IsChecked == true && PendingRows.Any();

    private void ReviewRequirement(object sender, RoutedEventArgs args) => UpdateCount();

    private void ClearReference(object sender, RoutedEventArgs args)
    {
        previousBundle = null;
        foreach (var row in selection.Rows)
        {
            row.Review = null;
            row.SetDisplay(true, false);
        }
        MembershipFilter.Visibility = ReferenceName.Visibility = Visibility.Collapsed;
        ArchiveStatus.Text = "Reference cleared. Current settings will be exported.";
        RefreshList();
    }

    private async void ApproveRemaining(object sender, RoutedEventArgs args)
    {
        var pending = PendingRows.ToArray();
        if (pending.Length == 0 || await Ask("Approve remaining changes?",
            $"Approve {pending.Length} selected configs including hidden rows, keeping any export corrections?",
            "Approve all", "") != ContentDialogResult.Primary) return;
        foreach (var row in pending)
        {
            row.Review!.Approve();
            row.SetDisplay(true, false);
        }
        ReloadReview();
    }

    private BundleRow[] ReviewRows => selection.Rows.Where(r => r.Selected &&
        r.Review is { Status: not "Unchanged" }).ToArray();

    private void RenderReview()
    {
        ReviewTools.Visibility = previousBundle == null ? Visibility.Collapsed : Visibility.Visible;
        if (previousBundle is not { } zip) return;
        var total = ReviewRows.Length;
        int pending = PendingRows.Count();
        NextPending.IsEnabled = total > 0;
        NextPending.Content = $"Review changes ({pending} pending)";
        ReviewProgress.Maximum = Math.Max(1, total);
        ReviewProgress.Value = total - pending;
        BundleSummary.Text += "\n" + string.Join(" · ", selection.Rows.Where(r => r.Selected)
            .GroupBy(r => r.Review!.Status).Select(g => $"{g.Count()} {g.Key}")) +
            $"\n{zip.Missing.Length} missing · {zip.Blocked.Length} blocked · {total - pending}/{total} reviewed";
    }

    private void SizeReview(object sender, SizeChangedEventArgs args)
    {
        ReviewCard.Width = args.NewSize.Width * .9;
        ReviewCard.Height = args.NewSize.Height * .9;
        bool narrow = ReviewCard.Width < 760;
        ReviewBody.RowDefinitions[0].Height = new GridLength(narrow ? 0.36 : 1, GridUnitType.Star);
        ReviewBody.RowDefinitions[1].Height = new GridLength(narrow ? 0.64 : 0, GridUnitType.Star);
        Grid.SetColumnSpan((FrameworkElement)ReviewBody.Children[0], narrow ? 2 : 1);
        Grid.SetRow(ReviewPane, narrow ? 1 : 0);
        Grid.SetColumn(ReviewPane, narrow ? 0 : 1);
        Grid.SetColumnSpan(ReviewPane, narrow ? 2 : 1);
        DrawSettings();
    }

    private void ReviewNext(object sender, RoutedEventArgs args)
    {
        Nav.IsEnabled = false;
        ReviewSearch.Text = "";
        ReviewFilter.SelectedIndex = PendingRows.Any() ? 0 : 1;
        ReviewOverlay.Visibility = Visibility.Visible;
        ReloadReview(Configs.SelectedItem as BundleRow);
        ReviewSearch.Focus(FocusState.Programmatic);
    }

    private void ReviewKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs args)
    {
        if (args.Key != Windows.System.VirtualKey.Escape) return;
        args.Handled = true;
        CloseReview(sender, args);
    }

    private void CloseReview(object sender, RoutedEventArgs args)
    {
        ReviewOverlay.Visibility = Visibility.Collapsed;
        Nav.IsEnabled = true;
        ReviewList.ItemsSource = null;
        if (MembershipFilter.SelectedIndex == 3 && !PendingRows.Any()) MembershipFilter.SelectedIndex = 0;
        RefreshList();
        NextPending.Focus(FocusState.Programmatic);
    }

    private void EditReview(object sender, RoutedEventArgs args)
    {
        var row = CurrentReview;
        CloseReview(sender, args);
        Search.Text = "";
        Nav.SelectedItem = ConfigLink;
        Configs.SelectedItem = row;
        if (row != null) Configs.ScrollIntoView(row);
    }

    private BundleRow? CurrentReview => ReviewList.SelectedItem as BundleRow;
    private void SearchReview(object sender, TextChangedEventArgs args) => ReloadReview(CurrentReview);
    private void FilterReview(object sender, SelectionChangedEventArgs args) => ReloadReview(CurrentReview);

    private void ReloadReview(BundleRow? preferred = null)
    {
        var rows = ReviewRows;
        int pending = PendingRows.Count();
        DialogProgress.Maximum = Math.Max(1, rows.Length);
        DialogProgress.Value = rows.Length - pending;
        ReviewSource.Text = $"{rows.Length - pending} of {rows.Length} reviewed · {pending} pending · {ReferenceName.Text}";
        ApproveRest.IsEnabled = pending > 0;
        var query = ReviewSearch.Text.Trim();
        var visible = rows.Where(r => (ReviewFilter.SelectedIndex == 1 ||
            r.Review!.Approved == (ReviewFilter.SelectedIndex == 2)) &&
            (r.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             r.Path.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
        ReviewList.ItemsSource = visible;
        ReviewList.SelectedItem = preferred != null && visible.Contains(preferred) ? preferred : visible.FirstOrDefault();
        if (CurrentReview != null) ReviewList.ScrollIntoView(CurrentReview);
        DrawSettings();
    }

    private void ChooseReview(object sender, SelectionChangedEventArgs args)
    {
        ReviewScroll.ChangeView(null, 0, null, true);
        DrawSettings();
    }

    private void ApproveNext(object sender, RoutedEventArgs args)
    {
        if (CurrentReview is not { } row) return;
        var visible = ReviewList.Items.OfType<BundleRow>().ToArray();
        row.Review!.Approve();
        row.SetDisplay(true, false);
        var next = visible.Skip(ReviewList.SelectedIndex + 1).Concat(visible).FirstOrDefault(r => r.Review!.Pending);
        ReloadReview(next);
    }

    private void ResetReview(object sender, RoutedEventArgs args) => ChangeReview(r => r.Reset());
    private void RestoreReview(object sender, RoutedEventArgs args) => ChangeReview(r => r.UsePrevious());

    private void ChangeReview(Action<BundleReview> change)
    {
        if (CurrentReview is not { } row) return;
        bool approved = row.Review!.Approved;
        change(row.Review);
        row.SetDisplay(true, false);
        if (!approved) DrawSettings();
        else
        {
            if (ReviewFilter.SelectedIndex == 2) ReviewFilter.SelectedIndex = 1;
            ReloadReview(row);
        }
    }

    private void DrawSettings()
    {
        var panel = ReviewSettings.Children;
        panel.Clear();
        var review = CurrentReview?.Review;
        ReviewTitle.Text = CurrentReview?.Name ?? (PendingRows.Any() ? "No matching mods" : "All changes reviewed");
        ReviewHint.Text = PendingRows.Any() ? "Try another filter or search." : "Choose All changes to revisit decisions or Done to return to Export.";
        ApproveNextButton.IsEnabled = review?.Pending == true;
        ResetReviewButton.IsEnabled = EditReviewButton.IsEnabled = review != null;
        RestoreCompatible.IsEnabled = false;
        if (review == null) return;
        ReviewHint.Text = review.Status == "Invalid ZIP config" ? "Unreadable reference. Approval accepts current settings."
            : review.Count == 0 ? "No visible changes. Private values may be masked."
            : $"{review.Status} · {review.Count} differences · Corrections affect only the exported ZIP.";
        bool compact = ReviewCard.Width < 920;
        for (int i = 0; i < review.Count; i++)
        {
            int index = i;
            var change = review[i];
            bool applied = review.Applied(i);
            bool added = change.Before == "(absent)";
            bool removed = change.After == "(absent)";
            var grid = new Grid { ColumnSpacing = 10, RowSpacing = 6, Padding = new Thickness(10),
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                CornerRadius = new CornerRadius(6) };
            for (int col = 0; col < (compact ? 1 : 4); col++)
                grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int n = 0; n < (compact ? 5 : 2); n++)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            void Cell(FrameworkElement element, int col)
            {
                Grid.SetColumn(element, compact ? 0 : col);
                Grid.SetRow(element, compact ? col : 0);
                grid.Children.Add(element);
            }
            var key = new StackPanel { Spacing = 4 };
            key.Children.Add(new TextBlock { Text = added ? "Added" : removed ? "Removed" : "Changed",
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
                    added ? "SystemFillColorSuccessBrush" : removed ? "SystemFillColorCriticalBrush" : "SystemFillColorCautionBrush"] });
            key.Children.Add(new TextBlock { Text = change.Key, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
            Cell(key, 0);
            string[] values = [change.Before, change.After, applied ? change.Before : change.After];
            string[] labels = ["Previous ZIP", "Current", applied ? "Export · corrected" : "Export"];
            for (int col = 0; col < 3; col++)
            {
                var value = values[col];
                var stack = new StackPanel { Spacing = 4 };
                stack.Children.Add(new TextBlock { Text = labels[col], FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
                if (value.Length > 120)
                {
                    text.MaxLines = 4;
                    var expand = new HyperlinkButton { Content = "Show more" };
                    expand.Click += (_, _) =>
                    {
                        text.MaxLines = text.MaxLines == 0 ? 4 : 0;
                        expand.Content = text.MaxLines == 0 ? "Show less" : "Show more";
                    };
                    stack.Children.Add(text);
                    stack.Children.Add(expand);
                }
                else stack.Children.Add(text);
                Cell(stack, col + 1);
            }
            if (review.Editable(i))
            {
                RestoreCompatible.IsEnabled |= !added;
                var button = new Button { Content = applied ? "Use current" : added ? "Exclude new setting" : "Use previous",
                    HorizontalAlignment = HorizontalAlignment.Right };
                button.Click += (_, _) => ChangeReview(r => r.Toggle(index));
                Grid.SetRow(button, compact ? 4 : 1);
                Grid.SetColumnSpan(button, compact ? 1 : 4);
                grid.Children.Add(button);
            }
            panel.Add(grid);
        }
    }
}
