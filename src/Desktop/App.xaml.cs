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
        if (arguments is ["--audit", ..])
        {
            var command = new ZipAuditCommand(new ZipSnapshotSource());
            Environment.Exit(command.Run(arguments, Console.Error));
        }

        window = new MainWindow();
        window.Activate();
    }
}
