using Evermore.ConfigManager.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private readonly DispatcherTimer monitor = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly string appearanceFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Evermore", "v2", "appearance.txt");
    private bool ready;

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Evermore.ico"));
        if (Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())
            SystemBackdrop = new MicaBackdrop();
        Browser.SizeChanged += (_, _) => UpdateLayoutMode();
        Nav.SelectedItem = HomeLink;
        int choice = 0;
        try { if (File.Exists(appearanceFile)) int.TryParse(File.ReadAllText(appearanceFile), out choice); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        ThemeChoice.SelectedIndex = Math.Clamp(choice, 0, 5) % 3;
        SystemAccent.IsOn = choice >= 3;
        Root.RequestedTheme = (ElementTheme)ThemeChoice.SelectedIndex;
        Root.ActualThemeChanged += (_, _) => PaintAccent();
        Root.Loaded += (_, _) => PaintAccent();
        PaintAccent();
        ready = true;
        ThemeChoice.SelectionChanged += AppearanceChanged;
        SystemAccent.Toggled += AppearanceChanged;
        monitor.Tick += (_, _) => UpdateGame();
        Closed += (_, _) => monitor.Stop();
        monitor.Start();
        UpdateGame();
    }

    private ContentDialog? editDialog;
    private TextBox? editor;

    private void UpdateGame()
    {
        var running = RestorePlan.GameRunning();
        EditButton.IsEnabled = !running && PreviewButton.IsEnabled && CurrentConfig?.Status != Core.ConfigStatus.Duplicate;
        if (editor != null && editDialog != null)
        {
            editor.IsReadOnly = running;
            editDialog.IsPrimaryButtonEnabled = !running;
            editDialog.Title = running ? "Game running · Editing locked" : "Edit original JSON";
        }
        GameState.Text = running ? "Stardew Valley is running. Close the game to edit or restore configs." : "Game closed";
        RestoreButton.IsEnabled = !running && active != null;
    }

    private void PaintAccent()
    {
        bool dark = Root.ActualTheme == ElementTheme.Dark;
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
        {
            var bar = AppWindow.TitleBar;
            var background = dark ? Windows.UI.Color.FromArgb(255, 19, 22, 30) : Windows.UI.Color.FromArgb(255, 250, 249, 245);
            var text = dark ? Windows.UI.Color.FromArgb(255, 246, 245, 240) : Windows.UI.Color.FromArgb(255, 25, 30, 39);
            var muted = dark ? Windows.UI.Color.FromArgb(255, 188, 194, 207) : Windows.UI.Color.FromArgb(255, 80, 89, 104);
            var hover = dark ? Windows.UI.Color.FromArgb(255, 53, 57, 72) : Windows.UI.Color.FromArgb(255, 217, 219, 222);
            bar.BackgroundColor = bar.InactiveBackgroundColor = background;
            bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = background;
            bar.ForegroundColor = bar.ButtonForegroundColor = text;
            bar.InactiveForegroundColor = bar.ButtonInactiveForegroundColor = muted;
            bar.ButtonHoverBackgroundColor = hover;
            bar.ButtonHoverForegroundColor = text;
            bar.ButtonPressedBackgroundColor = text;
            bar.ButtonPressedForegroundColor = background;
        }
        var pink = new SolidColorBrush(dark ? Windows.UI.Color.FromArgb(255,255,135,157)
            : Windows.UI.Color.FromArgb(255,191,33,69));
        if (SystemAccent.IsOn) Brand.ClearValue(TextBlock.ForegroundProperty);
        else Brand.Foreground = pink;
        foreach (var button in new[] { ScanButton, ExportButton })
        {
            if (SystemAccent.IsOn)
            {
                button.ClearValue(Control.BackgroundProperty);
                button.ClearValue(Control.ForegroundProperty);
            }
            else
            {
                button.Background = pink;
                button.Foreground = new SolidColorBrush(dark ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White);
            }
        }
    }

    private void AppearanceChanged(object sender, RoutedEventArgs args)
    {
        if (!ready) return;
        Root.RequestedTheme = (ElementTheme)ThemeChoice.SelectedIndex;
        PaintAccent();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(appearanceFile)!);
            File.WriteAllText(appearanceFile, (ThemeChoice.SelectedIndex + (SystemAccent.IsOn ? 3 : 0)).ToString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            PageTitle.Text = "Settings (appearance could not be saved)";
        }
    }

    private void UpdateLayoutMode()
    {
        bool wide = Browser.ActualWidth >= 740;
        DetailsColumn.Width = wide ? new GridLength(0.85, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(Details, wide ? 1 : 0);
        Grid.SetRow(Details, wide ? 0 : 1);
    }

    private void Shortcut(object sender, RoutedEventArgs args) =>
        Nav.SelectedItem = ((Button)sender).Tag switch
        {
            "Configs" => ConfigLink, "Compare" => CompareLink, _ => ArchiveLink
        };

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem page || Workspace == null) return;
        static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
        var home = page == HomeLink;
        var compare = page == CompareLink;
        var backup = page == ArchiveLink;
        var export = page == ExportLink;
        var settings = page == PreferencesLink;
        var about = page == AboutLink;
        PageTitle.Text = about ? "Evermore Config Manager 2.0" : page.Content.ToString();
        Hero.Visibility = Show(home || about);
        Dashboard.Visibility = Show(home);
        GameState.Visibility = LocationPanel.Visibility = Show(!settings && !about);
        Preferences.Visibility = Show(settings);
        EditStatus.Visibility = Browser.Visibility = Show(compare || export || page == ConfigLink);
        ArchiveActions.Visibility = ArchiveStatus.Visibility = Show(backup || export);
        ExportButton.Visibility = Show(export);
        BackupButton.Visibility = RestoreButton.Visibility = Show(backup);
        CompareButton.Visibility = ChangelogButton.Visibility = Diff.Visibility = Show(compare);
        OperationStatus.Visibility = Show(compare || backup);
        UpdateLayoutMode();
        Workspace.ChangeView(null, 0, null, true);
    }
}
