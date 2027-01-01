using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private async void TestReview(object sender, RoutedEventArgs args)
    {
        try
        {
            await Task.Yield();
            Nav.SelectedItem = ExportLink;
            var snapshot = new Core.Snapshot();
            items = new[] { "Alpha", "Beta" }.Select(name =>
            {
                var path = name + "/config.json";
                snapshot.Add(path, "{Speed:1}"u8.ToArray());
                return new Core.ModConfig("fixture", path, System.Text.Encoding.UTF8.GetBytes("{UniqueID:'" + name + "'}"),
                    "{Speed:2}"u8.ToArray(), new Dictionary<string, Core.Decision>());
            }).ToArray();
            BindScan();
            previousBundle = new(snapshot, selection.Rows);
            selection.ApplyPrevious(previousBundle, true);
            RefreshList();
            ReviewNext(NextPending, args);
            Root.UpdateLayout();
            if (Root.FindName("ReviewCard") is not Grid card || card.ActualWidth < Root.ActualWidth * .8)
                throw new Exception("Expected a wide review popup.");
            void Click(string title)
            {
                var button = Descendants(card).OfType<Button>().First(b => b.Content as string == title);
                var peer = new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(button);
                ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer).Invoke();
            }
            Click("Use previous");
            await Task.Delay(150);
            Click("Approve & next");
            await Task.Delay(150);
            if (!selection.Rows[0].Review!.Applied(0) || PendingRows.Count() != 1 ||
                !Descendants(card).OfType<TextBlock>().Any(t => t.Text == "Beta" && t.FontSize >= 18))
                throw new Exception("Expected corrected Alpha and focused Beta.");
            Click("Done");
            await Task.Delay(150);
            if (!Nav.IsEnabled || ReviewOverlay.Visibility != Visibility.Collapsed || !ReviewBlocked)
                throw new Exception("Closing should keep pending decisions.");
            ReviewNext(NextPending, args);
            Root.UpdateLayout();
            if (CurrentReview?.Name != "Beta") throw new Exception("Expected pending Beta on reopen.");
            Click("Approve & next");
            await Task.Delay(150);
            Click("Done");
            await Task.Delay(150);
            if (!ExportButton.IsEnabled || !NextPending.IsEnabled || !selection.Rows[0].Review!.Applied(0))
                throw new Exception("Completed review should allow export and retain corrections.");
            Console.WriteLine("Review popup passed.");
            Environment.Exit(0);
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); Environment.Exit(1); }
    }

}
