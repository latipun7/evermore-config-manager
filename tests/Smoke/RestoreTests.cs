using System.IO.Compression;
using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;

internal static class RestoreTests
{
    private static void Check(bool result, string message)
    {
        if (!result) throw new InvalidOperationException(message);
    }

    private static void Refuse<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Evermore restore ");
        try
        {
            var root = Path.Combine(temp.FullName, "Mods");
            string Add(string name, string text)
            {
                var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
                File.WriteAllText(Path.Combine(folder, "manifest.json"), $"{{UniqueID:'mod.{name}'}}");
                var file = Path.Combine(folder, "config.json");
                File.WriteAllText(file, text);
                return file;
            }
            string Zip(params (string Name, string Text)[] entries)
            {
                var file = Path.Combine(temp.FullName, Guid.NewGuid() + ".zip");
                using var zip = ZipFile.Open(file, ZipArchiveMode.Create);
                foreach (var (name, text) in entries)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(name + "/config.json").Open());
                    writer.Write(text);
                }
                return file;
            }
            const string current = "{Nested:{x:2222},ApiKey:'current-secret'}";
            const string prior = "{Nested:{x:1},ApiKey:'old-secret'}";
            var a = Add("Alpha", current);
            var b = Add("Beta", "{x:2}");
            Add("New", "{}");
            Add("Same", "{x:1}");
            var zip = Zip(("alpha", prior), ("Beta", "{x:123}"), ("Same", "{x:1}"), ("Gone", "{}"));
            var snapshot = new ZipSnapshotSource().Read(zip);
            var oldZip = Zip(("Before", "{}"), ("Nested/Example", "{Key:'old',Password:'first-private',Player:'old-player'}"),
                ("Same", "{}"));
            var newZip = Zip(("After", "{}"), ("nested/example", "{Key:'new',Password:'next-private',Player:'new-player'}"),
                ("Same", "{}"));
            var pair = Changelog.CompareArchives(new ZipSnapshotSource().Read(oldZip),
                new ZipSnapshotSource().Read(newZip), new ExportExclusions(["Player"], []));
            Check(pair.Count == 4 && pair.Single(r => r.IsRemoved).Name == "Before" &&
                pair.Single(r => r.IsNew).Name == "After" && pair.Single(r => r.Status == "Changed").Settings.Count == 1,
                "ZIP pair matches relative paths and protects private fields");
            var archiveRows = new BundleSelection();
            archiveRows.LoadComparison(pair);
            archiveRows.SelectVisible("", true, ["Changed", "New", "Removed"]);
            var pairReport = Changelog.Markdown(oldZip, newZip, pair, archiveRows.SelectedPaths);
            Check(pairReport.Contains(Path.GetFileName(oldZip)) && pairReport.Contains(Path.GetFileName(newZip))
                && pairReport.Contains("\"old\"") && pairReport.Contains("\"new\"")
                && !pairReport.Contains("\\u0022") && !pairReport.Contains("first-private")
                && !pairReport.Contains("next-private") && !pairReport.Contains("old-player")
                && pairReport.Contains("Removed config") && !archiveRows.Selected.Any(),
                "ZIP changelog includes both filenames and readable quotes without live selections");
            var literal = Changelog.Markdown(oldZip, newZip,
                [new ModChange("x", "x", "x", false, [new SettingChange("k", "\"\\\\u0022\"", "a|b")])], ["x"]);
            Check(literal.Contains(@"\\u0022") && !literal.Contains("a|b"), "Preserve literal escapes and table separators");
            var pending = ModScanner.Scan(root, new Dictionary<string, Decision>());
            var key = pending.Single(i => i.Name == "Alpha").Findings.Single().Fingerprint;
            var scan = ModScanner.Scan(root, new Dictionary<string, Decision> { [key] = Decision.Include });
            var rows = Changelog.Compare(scan, snapshot);
            Check(rows.Count == 4 && rows.Single(r => r.Name == "Same").Status == "Unchanged" &&
                rows.Single(r => r.Name == "New").IsNew, "New, unchanged and absent mods");
            var alpha = rows.Single(r => r.Name == "Alpha");
            Check(alpha.Settings.Single() == new SettingChange("Nested.x", "1", "2222"), "Masked-only differences");
            var report = Changelog.Markdown(zip, rows, scan.Where(i => i.Name != "Beta"));
            Check(report.Contains("Nested.x") && report.Contains("New config") &&
                !report.Contains("secret") && !report.Contains("Beta") && !report.Contains("Same"), "Selected report");
            var safe = ModScanner.Scan(root, new Dictionary<string, Decision> { [key] = Decision.Exclude });
            var masked = Changelog.Markdown(zip, Changelog.Compare(safe, snapshot), safe);
            Check(masked.Contains("[private]") && !masked.Contains("old-secret"), "Masked removal");

            RestorePlan Prepare() => RestorePlan.Prepare(root, zip, () => null);
            var plan = Prepare();
            Check(plan.Count == 2 && !File.Exists(plan.BackupPath), "Read-only plan");
            Refuse<OperationCanceledException>(() => plan.Execute(new CancellationToken(true)));
            Check(!File.Exists(plan.BackupPath), "Cancel before backup");
            var conflict = Prepare();
            File.WriteAllText(conflict.BackupPath, "existing");
            Refuse<IOException>(() => conflict.Execute());
            Check(File.ReadAllText(a) == current && File.ReadAllText(conflict.BackupPath) == "existing", "Backup failure");
            var stale = Prepare();
            File.WriteAllText(b, "{x:5}");
            Refuse<InvalidOperationException>(() => stale.Execute());
            Check(File.ReadAllText(a) == current, "Preflight before any write");
            File.WriteAllText(b, "{x:2}");
            var invalid = Zip(("Alpha", "{"));
            Refuse<InvalidDataException>(() => RestorePlan.Prepare(root, invalid, () => null));
            var traversal = Zip(("..", "{}"));
            Refuse<InvalidDataException>(() => RestorePlan.Prepare(root, traversal, () => null));

            using var stop = new CancellationTokenSource();
            var interrupted = Prepare();
            Refuse<OperationCanceledException>(() => interrupted.Execute(stop.Token, _ => stop.Cancel()));
            Check(interrupted.BackupVerified && interrupted.Completed == 1 && File.ReadAllText(a) == prior &&
                File.ReadAllText(b) == "{x:2}" && File.ReadAllText(interrupted.JournalPath).Contains("DONE Alpha/config.json"),
                "Partial restore journal");
            var recovery = RestorePlan.Prepare(root, interrupted.BackupPath, () => null);
            recovery.Execute();
            Check(File.ReadAllText(a) == current && recovery.Completed == 1, "Restore from private backup");
            var full = Prepare();
            full.Execute();
            Check(full.Completed == 2 && File.ReadAllText(a) == prior && File.ReadAllText(b) == "{x:123}" &&
                !Directory.Exists(Path.Combine(root, "Gone")) && Prepare().Count == 0, "Full restore");
            Console.WriteLine("Masked changelog, backup failure, interruption and recovery passed.");

            var beta = ModScanner.Scan(root, new Dictionary<string, Decision>()).Single(i => i.Name == "Beta");
            RestorePlan Edit(string json) => RestorePlan.PrepareEdit(root, beta, json, temp.FullName, () => null);
            Refuse<InvalidDataException>(() => Edit("{x:1,x:2}"));
            Refuse<InvalidDataException>(() => Edit("[]"));
            var staleEdit = Edit("{x:9}");
            File.WriteAllText(b, "{x:8}");
            Refuse<InvalidOperationException>(() => staleEdit.Execute());
            Check(File.ReadAllText(b) == "{x:8}", "Preserve external edits");
            File.WriteAllText(b, "{x:123}");
            var edit = Edit("{x:42}");
            edit.Execute();
            Check(edit.BackupVerified && File.ReadAllText(b) == "{x:42}", "Save edited config");
            RestorePlan.Prepare(root, edit.BackupPath, () => null).Execute();
            Check(File.ReadAllText(b) == "{x:123}", "Recover edited config");
            Console.WriteLine("JSON edit validation, stale input protection and rollback passed.");

            var staging = Directory.CreateDirectory(Path.Combine(temp.FullName, "Staging")).FullName;
            var target = Path.Combine(staging, "config.json");
            File.WriteAllText(target, "{x:5}");
            var link = Add("Link", "{}");
            File.Delete(link);
            try { File.CreateSymbolicLink(link, target); }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
            {
                Console.WriteLine("Skipped symlink fixture: " + e.GetType().Name);
                return;
            }
            var linked = Zip(("Link", "{x:6}"));
            Refuse<InvalidDataException>(() => RestorePlan.Prepare(root, linked, () => null));
            var changed = RestorePlan.Prepare(root, linked, () => root);
            File.Delete(link);
            File.CreateSymbolicLink(link, b);
            Refuse<InvalidDataException>(() => changed.Execute());
            Check(File.ReadAllText(b) == "{x:123}", "Retargeted link must not be written");
            File.Delete(link);
            File.CreateSymbolicLink(link, target);
            RestorePlan.Prepare(root, linked, () => root).Execute();
            Check(File.ReadAllText(target) == "{x:6}" && File.ResolveLinkTarget(link, true) != null, "Linked restore");
            Console.WriteLine("Steam-only symlink restore and target revalidation passed.");
        }
        finally { temp.Delete(recursive: true); }
    }
}
