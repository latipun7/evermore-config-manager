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
        var original = reader.ReadToEnd();
        SettingsDraft? draft = null;
        var focus = ReferenceEquals(sender, EditFindingButton) ? SelectedFinding?.Path.Replace(".", " › ") : null;
        if (ReferenceEquals(sender, SettingsEditorButton) || focus != null)
        {
            try { draft = new SettingsDraft(original); }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or NotSupportedException or InvalidOperationException)
            {
                if (focus == null)
                {
                    EditStatus.Text = "Use Edit original JSON for nonstandard JSON or more than 250 fields.";
                    return;
                }
            }
            if (focus != null && draft != null && !draft.Fields.Any(field => MatchesFinding(field, focus)))
                draft = null;
            if (draft?.Fields.Count == 0)
            {
                EditStatus.Text = "No editable values found. Use Edit original JSON to add settings.";
                return;
            }
        }
        var input = draft == null ? JsonView(original, false) : null;
        var initial = input == null ? null : ReadJson(input);
        Control surface = draft == null ? input! : BuildForm(draft, item.Name, focus);
        var message = new TextBlock
        {
            Text = "Contains original private values. Saving writes UTF-8 after verifying a private backup.",
            TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
        };
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot, RequestedTheme = Root.ActualTheme,
            Content = new StackPanel { Spacing = 10, Children = { surface, message } },
            PrimaryButtonText = "Save config", CloseButtonText = "Discard",
            PrimaryButtonStyle = (Style)Application.Current.Resources["AccentButtonStyle"]
        };
        if (!SystemAccent.IsOn) dialog.Resources.MergedDictionaries.Add(CreateAccentResources());
        bool saved = false;
        editor = surface;
        editDialog = dialog;
        UpdateGame();
        dialog.PrimaryButtonClick += async (_, click) =>
        {
            if (draft?.Fields.Any(field => !field.Valid) == true)
            {
                message.Text = "Correct invalid numbers before saving. Use a period as the decimal separator.";
                click.Cancel = true;
                return;
            }
            if (draft == null ? ReadJson(input!) == initial : !draft.Fields.Any(field => field.Changed)) return;
            var deferral = click.GetDeferral();
            RestorePlan? plan = null;
            try
            {
                var json = draft?.Render() ?? JsonEditorText.ForSave(ReadJson(input!));
                savingEdit = true;
                surface.IsEnabled = false;
                message.Text = "Validating config and backing up the original…";
                await Task.Run(() =>
                {
                    var folder = Path.Combine(Path.GetDirectoryName(appearanceFile)!, "Backups");
                    plan = RestorePlan.PrepareEdit(root, item, json, folder, () => SteamLocations.Resolve().Detected);
                    Directory.CreateDirectory(folder);
                    plan.Execute();
                });
                saved = true;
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
                savingEdit = false;
                UpdateGame();
                deferral.Complete();
            }
        };
        try
        {
            await dialog.ShowAsync();
            if (saved)
                await ScanAsync();
        }
        finally
        {
            editor = null;
            editDialog = null;
        }
    }

    private static bool MatchesFinding(SettingsDraft.Field field, string focus) => field.Label == focus ||
        field.Label.StartsWith(focus + "[", StringComparison.Ordinal) ||
        field.Label.StartsWith(focus + " › ", StringComparison.Ordinal);

    private static ScrollViewer BuildForm(SettingsDraft draft, string name, string? focus)
    {
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var rows = new StackPanel { Spacing = 14, Padding = new Thickness(0, 0, 14, 0) };
        void Refresh() => summary.Text = $"{name} · {draft.Fields.Count} settings · {draft.Fields.Count(f => f.Changed)} pending";
        Refresh();
        rows.Children.Add(summary);
        foreach (var field in draft.Fields.OrderByDescending(f => focus != null && MatchesFinding(f, focus)))
        {
            var group = new StackPanel { Spacing = 4 };
            var reset = new Button { Content = "Undo", Visibility = Visibility.Collapsed };
            var warning = new TextBlock { Text = "Enter a JSON number, for example 1.5.", Visibility = Visibility.Collapsed };
            void Change(string value)
            {
                field.Value = value;
                reset.Visibility = field.Changed ? Visibility.Visible : Visibility.Collapsed;
                warning.Visibility = field.Valid ? Visibility.Collapsed : Visibility.Visible;
                Refresh();
            }
            if (field.Type is System.Text.Json.JsonTokenType.True or System.Text.Json.JsonTokenType.False)
            {
                var toggle = new ToggleSwitch { Header = field.Label, IsOn = field.Value == "true" };
                toggle.Toggled += (_, _) => Change(toggle.IsOn ? "true" : "false");
                reset.Click += (_, _) => { field.Reset(); toggle.IsOn = field.Value == "true"; };
                group.Children.Add(toggle);
            }
            else
            {
                var number = field.Type == System.Text.Json.JsonTokenType.Number;
                var box = new TextBox
                {
                    Header = number ? field.Label + "  ·  Number" : field.Label,
                    AcceptsReturn = !number && field.Value.IndexOfAny(['\r', '\n']) >= 0,
                    TextWrapping = TextWrapping.Wrap, Text = field.Value,
                    IsSpellCheckEnabled = false, IsTextPredictionEnabled = false
                };
                var initialText = box.Text;
                var initialValue = field.Value;
                box.TextChanged += (_, _) => Change(box.Text == initialText ? initialValue : box.Text);
                reset.Click += (_, _) => box.Text = initialText;
                group.Children.Add(box);
            }
            group.Children.Add(warning);
            group.Children.Add(reset);
            rows.Children.Add(group);
        }
        return new ScrollViewer { Content = rows, MaxHeight = 400, MinWidth = 275 };
    }
}
