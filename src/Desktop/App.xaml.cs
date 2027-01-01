using Microsoft.UI.Xaml;
using Evermore.ConfigManager.Infrastructure;

namespace Evermore.ConfigManager;

public partial class App : Application
{
    private Window? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var arguments = Environment.GetCommandLineArgs()[1..];
        if (arguments is ["--detect"])
        {
            try
            {
                var location = SteamLocations.Resolve();
                var count = location.Active is null ? 0 : ModsSnapshotSource.ConfigFiles(location.Active).Count();
                Console.WriteLine(location.Detected);
                Console.WriteLine(location.Active);
                Console.WriteLine(count);
                Environment.Exit(0);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("Could not inspect Steam libraries or the active Mods folder.");
                Environment.Exit(1);
            }
        }
        if (arguments is ["--audit", ..])
        {
            var command = new ZipAuditCommand(new ZipSnapshotSource());
            Environment.Exit(command.Run(arguments, Console.Error));
        }

#if DEBUG
        if (arguments is not (["--test-review"] or ["--test-accent"]))
#endif
        {
            try { AppStorage.Migrate(AppStorage.Root); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                window = new Window
                {
                    Title = "Evermore Config Manager",
                    Content = new Microsoft.UI.Xaml.Controls.TextBlock
                    {
                        Margin = new Thickness(32),
                        TextWrapping = TextWrapping.Wrap,
                        Text = $"Could not migrate settings to {AppStorage.Root}. Close other instances, check file permissions and restart.\n{ex.Message}"
                    }
                };
                window.Activate();
                return;
            }
        }
        window = new MainWindow();
        window.Activate();
    }
}
