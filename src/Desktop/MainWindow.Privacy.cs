using Evermore.ConfigManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private Finding? SelectedFinding
    {
        get
        {
            var index = FindingChoice.SelectedIndex;
            return CurrentConfig is { } mod && index >= 0 && index < mod.Findings.Length
                ? mod.Findings[index] : null;
        }
    }

    private string DecisionLabel(Finding finding) => finding.Decision == Decision.Pending
        ? "Pending review" : $"{finding.Decision} · {Persistence(finding.Fingerprint)}";

    private string Persistence(string key) => reviews.IsSessionOnly(key) ? "Session only" : "Remembered";

    private void ShowFindings(ModConfig? mod)
    {
        FindingChoice.ItemsSource = null;
        FindingPanel.Visibility = Visibility.Collapsed;
        if (mod == null || mod.Findings.IsEmpty || mod.Status == ConfigStatus.Duplicate) return;
        FindingChoice.ItemsSource = mod.Findings.Select(f => f.Path).ToArray();
        var pending = Array.FindIndex(mod.Findings.ToArray(), f => f.Decision == Decision.Pending);
        FindingChoice.SelectedIndex = Math.Max(0, pending);
        FindingPanel.Visibility = Visibility.Visible;
    }

    private void FindingChanged(object sender, SelectionChangedEventArgs args)
    {
        if (SelectedFinding is not { } finding) return;
        FindingDetails.Text = $"{finding.Path}\n{finding.Reason}\n{DecisionLabel(finding)}";
        ChangeDecisionButton.Content = finding.Decision == Decision.Pending ? "Review finding" : "Change decision";
        ResetDecisionButton.IsEnabled = finding.Decision != Decision.Pending;
    }

    private async void ChangeDecision(object sender, RoutedEventArgs args)
    {
        if (CurrentConfig is { } mod && SelectedFinding is { } finding)
            await ReviewFindings(mod, [finding]);
    }

    private async void ResetDecision(object sender, RoutedEventArgs args)
    {
        if (SelectedFinding is { } finding) await ConfirmReset(finding.Fingerprint, finding.Path);
    }

    private async Task ConfirmReset(string? key, string label)
    {
        if (await Ask(key == null ? "Reset all decisions?" : "Reset decision?",
            $"{label}\n\nAffected findings will require review before export. Config files and custom privacy rules stay unchanged.",
            "Reset", "") != ContentDialogResult.Primary) return;
        try
        {
            if (key == null) reviews.ResetAll();
            else reviews.Reset(key);
            RuleStatus.Text = "Review decisions updated.";
            await ScanAsync();
        }
        catch (Exception ex) when (ArchiveError(ex))
        {
            RuleStatus.Text = EditStatus.Text = "Could not reset decisions. Check access to the settings folder.";
        }
    }

    private async void ManageDecisions(object sender, RoutedEventArgs args)
    {
        IReadOnlyDictionary<string, Decision> decisions;
        try { decisions = reviews.Current(); }
        catch (Exception ex) when (ArchiveError(ex))
        {
            RuleStatus.Text = "Could not read review decisions. Check rules.json and folder access.";
            return;
        }
        var labels = new Dictionary<string, string>();
        foreach (var mod in items)
            foreach (var finding in mod.Findings)
                labels[finding.Fingerprint] = $"{mod.Name} · {finding.Path}\n{finding.Reason}";

        var rows = decisions.Select(pair => (Key: pair.Key,
            Label: labels.GetValueOrDefault(pair.Key, $"Outside current scan · ID {pair.Key[..Math.Min(12, pair.Key.Length)]}") +
                $"\n{pair.Value} · {Persistence(pair.Key)}")).OrderBy(row => row.Label, StringComparer.OrdinalIgnoreCase).ToArray();
        var list = new ListView { MaxHeight = 320, ItemsSource = rows.Select(row => row.Label).ToArray() };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = rows.Length == 0 ? "No review decisions yet." :
                "Select a decision to reset it. Decisions outside the current scan have only an ID. Reset all affects every Mods folder and this session."
        });
        panel.Children.Add(list);
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot, RequestedTheme = Root.ActualTheme, Title = "Manage review decisions",
            Content = panel, PrimaryButtonText = "Reset selected", IsPrimaryButtonEnabled = false,
            SecondaryButtonText = "Reset all", IsSecondaryButtonEnabled = rows.Length > 0,
            CloseButtonText = "Close", DefaultButton = ContentDialogButton.Close
        };
        list.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = list.SelectedIndex >= 0;
        var choice = await dialog.ShowAsync();
        if (choice == ContentDialogResult.Secondary)
            await ConfirmReset(null, "Remove all remembered and session decisions across every Mods folder.");
        else if (choice == ContentDialogResult.Primary && list.SelectedIndex >= 0)
        {
            var row = rows[list.SelectedIndex];
            await ConfirmReset(row.Key, row.Label);
        }
    }
}
