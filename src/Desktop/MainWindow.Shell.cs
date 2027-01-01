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
        var version = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(
            typeof(MainWindow).Assembly)?.InformationalVersion.Split('+')[0];
        BuildVersion.Text = $"Version {version} · Windows x64 · .NET {Environment.Version}";
        DataPath.Text = $"Preferences and edit backups: {Path.GetDirectoryName(appearanceFile)}";
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Evermore.ico"));
        if (Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())
            SystemBackdrop = new MicaBackdrop();
        // Keep the scroll extent independent of the selected mod and its path length.
        Workspace.SizeChanged += (_, args) =>
        {
            Surface.Width = args.NewSize.Width;
            PageContent.Width = Math.Clamp(args.NewSize.Width - 56, 0, 1080);
        };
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
#if DEBUG
        if (Environment.GetCommandLineArgs() is [_, "--test-review"])
        {
            Surface.Loaded -= LoadLocation;
            Root.Loaded += TestReview;
            return;
        }
        if (Environment.GetCommandLineArgs() is [_, "--test-accent"])
        {
            Surface.Loaded -= LoadLocation;
            Root.Loaded += TestAccent;
            return;
        }
#endif
        ThemeChoice.SelectionChanged += AppearanceChanged;
        SystemAccent.Toggled += AppearanceChanged;
        monitor.Tick += (_, _) => UpdateGame();
        Closed += (_, _) => monitor.Stop();
        monitor.Start();
        UpdateGame();
    }

    private ContentDialog? editDialog;
    private Control? editor;
    private bool savingEdit;

    private void UpdateGame()
    {
        var running = RestorePlan.GameRunning();
        EditFindingButton.IsEnabled = SettingsEditorButton.IsEnabled = EditButton.IsEnabled =
            !running && PreviewButton.IsEnabled && CurrentConfig?.Status != Core.ConfigStatus.Duplicate;
        if (editor != null && editDialog != null)
        {
            editor.IsEnabled = !running && !savingEdit;
            editDialog.IsPrimaryButtonEnabled = !running && !savingEdit;
            editDialog.Title = running ? "Game running · Editing locked" : editor is RichEditBox ? "Edit original JSON" : "Edit settings";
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
        var panel = dark ? Windows.UI.Color.FromArgb(255, 19, 22, 30) : Windows.UI.Color.FromArgb(255, 250, 249, 245);
        Workspace.Background = new SolidColorBrush(panel);
        FadeEnd.Color = panel;
        panel.A = 145;
        FadeMiddle.Color = panel;
        panel.A = 0;
        FadeStart.Color = panel;
        ApplyControlAccent();
    }

    private readonly ResourceDictionary evermoreAccent = CreateAccentResources();

    private static ResourceDictionary CreateAccentResources()
    {
        var resources = new ResourceDictionary();
        resources.ThemeDictionaries["Light"] = Palette(191, 33, 69);
        resources.ThemeDictionaries["Default"] = Palette(255, 135, 157);
        resources.ThemeDictionaries["HighContrast"] = new ResourceDictionary();
        return resources;

        static ResourceDictionary Palette(byte r, byte g, byte b)
        {
            var brushes = new ResourceDictionary();
            SolidColorBrush Tint(byte alpha) => new(Windows.UI.Color.FromArgb(alpha, r, g, b));
            brushes["NavigationViewSelectionIndicatorForeground"] = Tint(255);
            foreach (var (state, opacity, selection) in new (string, byte, byte)[]
                     { ("", 255, 32), ("PointerOver", 228, 48), ("Pressed", 204, 64) })
            {
                var fill = Tint(opacity);
                foreach (var prefix in new[] { "AccentButtonBackground", "HyperlinkButtonForeground",
                    "RadioButtonOuterEllipseCheckedStroke", "RadioButtonOuterEllipseCheckedFill", "CheckBoxCheckBackgroundFillChecked",
                    "CheckBoxCheckBackgroundStrokeChecked", "ToggleSwitchFillOn", "ToggleSwitchStrokeOn" })
                    brushes[prefix + state] = fill;
                brushes["ListViewItemSelectionIndicator" + state + "Brush"] = fill;
                brushes["ListViewItemBackgroundSelected" + state] = Tint(selection);
            }
            return brushes;
        }
    }

    private Task<ContentDialogResult> ShowDialog(ContentDialog dialog)
    {
        // WinUI hosts dialogs in a popup outside the window's resource scope.
        dialog.XamlRoot = Root.XamlRoot;
        dialog.RequestedTheme = Root.ActualTheme;
        if (!SystemAccent.IsOn) dialog.Resources.MergedDictionaries.Add(CreateAccentResources());
        return dialog.ShowAsync().AsTask();
    }

    private void ApplyControlAccent()
    {
        var dictionaries = Root.Resources.MergedDictionaries;
        bool enabled = !SystemAccent.IsOn;
        Brand.Foreground = new SolidColorBrush(enabled ? Windows.UI.Color.FromArgb(255, 255, 135, 157)
            : Microsoft.UI.Colors.White);
        if (dictionaries.Contains(evermoreAccent) == enabled) return;
        if (enabled) dictionaries.Add(evermoreAccent);
        else dictionaries.Remove(evermoreAccent);

        // Refresh existing template state brushes after switching accent providers.
        if (!Root.IsLoaded) return;
        Nav.RequestedTheme = Root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        Nav.RequestedTheme = ElementTheme.Default;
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
        DetailsColumn.Width = wide ? new GridLength(ComparisonDetails.Visibility == Visibility.Visible ? 1.25 : 0.85, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(Details, wide ? 1 : 0);
        Grid.SetRow(Details, wide ? 0 : 1);
    }

    private void Shortcut(object sender, RoutedEventArgs args) =>
        Nav.SelectedItem = ((Button)sender).Tag switch
        {
            "Settings" => PreferencesLink, "Configs" => ConfigLink, "Compare" => CompareLink, _ => ArchiveLink
        };

    private void CopyDiagnostics(object sender, RoutedEventArgs args)
    {
        var details = string.Join(Environment.NewLine,
            $"Evermore Config Manager · {BuildVersion.Text}",
            $"Windows build: {Environment.OSVersion.Version}",
            $"Theme: {Root.RequestedTheme} ({Root.ActualTheme})",
            $"Accent: {(SystemAccent.IsOn ? "Windows" : "Evermore")}");
        try
        {
            var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
            data.SetText(details);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
            DiagnosticStatus.Text = "Diagnostics copied. No file paths, mod names or config values included.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            DiagnosticStatus.Text = "Clipboard unavailable. Try again or copy the version above.";
        }
    }

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem page || page == DistributionGroup || Workspace == null) return;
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
        PageTitle.Visibility = Show(!home);
        PageContent.Margin = new Thickness(0, home ? 0 : 24, 0, 24);
        LocationPanel.Visibility = Show(settings);
        MissingFolder.Visibility = Show(!settings && !about);
        GameState.Visibility = Show(home || backup || page == ConfigLink);
        ScanStatus.Visibility = Show(home || settings || page == ConfigLink);
        BulkActions.Visibility = Show(compare || export);
        foreach (var row in selection.Rows) row.SetDisplay(compare || export, compare);
        Preferences.Visibility = Show(settings);
        AboutPanel.Visibility = Show(about);
        Browser.Visibility = Show(compare || export || page == ConfigLink);
        EditStatus.Visibility = ConfigDetails.Visibility = Show(page == ConfigLink);
        ExportDetails.Visibility = Show(export);
        StatusFilter.Visibility = Show(compare);
        ComparisonDetails.Visibility = CompareStatus.Visibility = Show(compare);
        if (Browser.Visibility == Visibility.Visible)
        {
            RefreshList();
            if (compare) UpdateDiff();
            if (export) UpdateBundlePreview();
        }
        ArchiveActions.Visibility = ArchiveStatus.Visibility = Show(backup || export);
        ExportButton.Visibility = Show(export);
        SelectZipButton.Visibility = Show(export);
        MembershipFilter.Visibility = ReferenceName.Visibility = Show(export && previousBundle != null);
        BackupButton.Visibility = RestoreButton.Visibility = Show(backup);
        PairButton.Visibility = CompareButton.Visibility = ChangelogButton.Visibility = Show(compare);
        ZipActions.Visibility = Show(compare || backup);
        OperationStatus.Visibility = Show(backup);
        if (backup || export) ArchiveStatus.Text = backup ? "Private backups contain original values." : "Bundles use checked rows and apply exclusions.";
        DisplayOutput(page);
        UpdateLayoutMode();
        Workspace.ChangeView(null, 0, null, true);
    }
}
