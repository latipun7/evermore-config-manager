using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private async void EditJson(object sender, RoutedEventArgs args)
    {
        if (active is not { } root || CurrentConfig is not { } item || RestorePlan.GameRunning()) return;
        using var reader = new StreamReader(new MemoryStream(item.OriginalBytes()));
        var input = new TextBox
        {
            Text = reader.ReadToEnd(), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono"), MinHeight = 160, MaxHeight = 320,
            IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, Header = item.Name
        };
        var initial = input.Text;
        ScrollViewer.SetVerticalScrollBarVisibility(input, ScrollBarVisibility.Auto);
        var message = new TextBlock
        {
            Text = "Contains original private values. Saving writes UTF-8 after verifying a private backup.",
            TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
        };
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot, RequestedTheme = Root.ActualTheme,
            Content = new StackPanel { Spacing = 10, Children = { input, message } },
            PrimaryButtonText = "Save config", CloseButtonText = "Discard"
        };
        editor = input;
        editDialog = dialog;
        UpdateGame();
        dialog.PrimaryButtonClick += async (_, click) =>
        {
            if (input.Text == initial) return;
            var deferral = click.GetDeferral();
            RestorePlan? plan = null;
            try
            {
                var json = input.Text;
                input.IsEnabled = false;
                message.Text = "Validating config and backing up the original…";
                await Task.Run(() =>
                {
                    var folder = Path.Combine(Path.GetDirectoryName(appearanceFile)!, "Backups");
                    plan = RestorePlan.PrepareEdit(root, item, json, folder, () => SteamLocations.Resolve().Detected);
                    Directory.CreateDirectory(folder);
                    plan.Execute();
                });
                EditStatus.Text = $"Saved {item.Name}. Private backup: {plan!.BackupPath}";
            }
            catch (Exception ex) when (ArchiveError(ex))
            {
                click.Cancel = true;
                message.Text = plan?.BackupVerified == true
                    ? $"Save interrupted. Check the file. Private backup: {plan.BackupPath}"
                    : ex is InvalidDataException && plan == null
                        ? "Check the JSON object, duplicate keys, file size and target path."
                        : "Save blocked. Close the game, check file access or rescan if files changed.";
            }
            finally
            {
                input.IsEnabled = true;
                deferral.Complete();
            }
        };
        try
        {
            if (await dialog.ShowAsync() == ContentDialogResult.Primary && input.Text != initial)
                await ScanAsync();
        }
        finally
        {
            editor = null;
            editDialog = null;
        }
    }
}
