using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private async void TestAccent(object sender, RoutedEventArgs args)
    {
        try
        {
            await Task.Yield();
            if (new AccessibilitySettings().HighContrast)
                throw new Exception("Run this palette test with Windows high contrast off.");
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            foreach (var windows in new[] { false, true, false })
            {
                SystemAccent.IsOn = windows;
                Root.RequestedTheme = theme;
                PaintAccent();
                foreach (var (page, button) in new[] { (PreferencesLink, SaveRulesButton),
                    (ConfigLink, SettingsEditorButton), (ExportLink, ExportButton) })
                {
                    Nav.SelectedItem = page;
                    button.IsEnabled = true;
                    Root.UpdateLayout();
                    CheckButton(button, theme, windows);
                }
                Nav.SelectedItem = AboutLink;
                Root.UpdateLayout();
                var link = Descendants(AboutPanel).OfType<HyperlinkButton>().First();
                var expectedLink = windows ? new UISettings().GetColorValue(theme == ElementTheme.Light
                    ? UIColorType.AccentDark2 : UIColorType.AccentLight3) : Expected(theme, false);
                CheckColor("About link", link.Foreground, expectedLink);

                await CheckDialog(Ask("Accent test", "Disposable dialog", "Test", ""), "CloseButton", theme, windows);
                var radio = new RadioButton { Content = "Sample", IsChecked = true };
                var editorDialog = CreateEditorDialog(radio, new TextBlock());
                await CheckDialog(ShowDialog(editorDialog), "PrimaryButton", theme, windows);
            }
            Console.WriteLine("Desktop accent checks passed.");
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            Environment.Exit(1);
        }
    }

    private async Task CheckDialog(Task<ContentDialogResult> result, string accent, ElementTheme theme, bool windows)
    {
        ContentDialog? dialog = null;
        for (var attempt = 0; attempt < 60 && dialog == null; attempt++)
        {
            await Task.Delay(50);
            dialog = VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)
                .SelectMany(p => Descendants(p.Child)).OfType<ContentDialog>().FirstOrDefault(d => d.IsLoaded);
        }
        if (dialog == null) throw new Exception("Dialog did not open.");
        dialog.UpdateLayout();
        var buttons = Descendants(dialog).OfType<Button>().ToArray();
        CheckButton(buttons.Single(b => b.Name == accent), theme, windows);
        if (accent == "PrimaryButton")
        {
            var discard = buttons.Single(b => b.Name == "CloseButton");
            if ((discard.Background as SolidColorBrush)?.Color == Expected(theme, windows))
                throw new Exception("Discard must remain neutral.");
            var radio = Descendants(dialog).OfType<RadioButton>().Single();
            var circle = Descendants(radio).OfType<Microsoft.UI.Xaml.Shapes.Ellipse>().Single(e => e.Name == "CheckOuterEllipse");
            CheckColor("Checked radio", circle.Fill, Expected(theme, windows));
        }
        dialog.Hide();
        await result;
    }

    private static Windows.UI.Color Expected(ElementTheme theme, bool windows, byte alpha = 255) =>
        windows ? new UISettings().GetColorValue(theme == ElementTheme.Light ? UIColorType.AccentDark1 : UIColorType.AccentLight2)
        : theme == ElementTheme.Light ? Windows.UI.Color.FromArgb(alpha, 191, 33, 69)
        : Windows.UI.Color.FromArgb(alpha, 255, 135, 157);

    private static void CheckColor(string name, Brush brush, Windows.UI.Color expected)
    {
        var color = (brush as SolidColorBrush)?.Color;
        if (color != expected) throw new Exception($"{name}: expected {expected}, got {color}");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(node, i))) yield return child;
    }

    private static void CheckButton(Button button, ElementTheme theme, bool windows)
    {
        button.ApplyTemplate();
        var presenter = (ContentPresenter)VisualTreeHelper.GetChild(button, 0);
        foreach (var (state, alpha) in new[] { ("Normal", 255), ("PointerOver", 228), ("Pressed", 204) })
        {
            if (!VisualStateManager.GoToState(button, state, false)) throw new Exception($"Missing state {state}");
            CheckColor($"{button.Name} {theme} {state} Windows={windows}", presenter.Background,
                Expected(theme, windows, (byte)alpha));
        }
        VisualStateManager.GoToState(button, "Normal", false);
    }
}
