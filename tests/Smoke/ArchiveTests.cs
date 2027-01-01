using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;

internal static class ArchiveTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static Dictionary<string, byte[]> Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var input = e.Open();
            using var buffer = new MemoryStream();
            input.CopyTo(buffer);
            return buffer.ToArray();
        });
    }

    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Evermore archives ");
        try
        {
            var root = Path.Combine(temp.FullName, "Mods");
            var backup = Path.Combine(temp.FullName, "backup.zip");
            var bundle = Path.Combine(temp.FullName, "bundle.zip");
            var failed = Path.Combine(temp.FullName, "failed.zip");
            string Add(string folder, string id, string content)
            {
                var dir = Directory.CreateDirectory(Path.Combine(root, folder)).FullName;
                File.WriteAllText(Path.Combine(dir, "manifest.json"), $"{{UniqueID:'{id}'}}");
                var path = Path.Combine(dir, "config.json");
                File.WriteAllText(path, content, new UTF8Encoding(true));
                return path;
            }

            var alpha = Add("Group/Alpha", "a", "{/*private*/Nested:{ApiKey:'hidden'},Keep:42}\r\n");
            var beta = Add("Beta", "b", "{x:1}");
            Add("Other", "other", "{}");
            Add("Pending", "p", "{Password:'pending'}");
            Add("Bad", "bad", "[]");
            Add("DupA", "dup", "{}");
            Add("DupB", "dup", "{}");
            var rules = new Dictionary<string, Decision>();
            var first = ModScanner.Scan(root, rules);
            rules[first.Single(i => i.Id == "a").Findings.Single().Fingerprint] = Decision.Exclude;
            var scan = ModScanner.Scan(root, rules);
            var selection = new BundleSelection();
            selection.Update(root, scan);
            Check(selection.Filter("").First().Name == "Alpha", "Display nested Alpha before root-level Bad");
            var archives = new BundleSelection();
            archives.LoadComparison([new("A/Beta/config.json", "Beta", "", true, []),
                new("Z/alpha/config.json", "alpha", "", true, [])]);
            Check(archives.Filter("", ["New"]).First().Name == "alpha", "Sort ZIP rows by name ignoring case");
            selection.Rows.Single(r => r.Config?.Id == "a").Comparison = "Changed";
            selection.Rows.Single(r => r.Name == "Beta").Comparison = "New";
            Check(selection.Filter("", ["Changed"]).Single().Config?.Id == "a" &&
                selection.Filter("Beta", ["Changed"]).Length == 0, "Comparison filter intersects search");
            Check(selection.Filter("", ["Changed", "New"]).Length == 2, "Combine comparison statuses");
            selection.SelectVisible("", true, ["New"]);
            selection.SelectVisible("", true, ["Changed"]);
            selection.SelectVisible("", false, ["Changed"]);
            Check(selection.Selected.Single().Name == "Beta", "Filtered bulk actions preserve hidden choices");
            selection.SelectVisible("", false);
            selection.SelectVisible("Alpha", true);
            selection.SelectVisible("Beta", true);
            selection.SelectVisible("Pending", true);
            selection.SelectVisible("Dup", true);
            Check(selection.Selected.Count() == 2, "Hidden choices and blocked entries");
            selection.SelectVisible("Beta", false);
            Check(selection.Selected.Single().Id == "a", "Clear visible only");
            selection.SelectVisible("Beta", true);
            selection.Update(root, ModScanner.Scan(root, rules));
            Check(selection.Selected.Count() == 2, "Preserve eligible selections");
            ConfigArchive.Backup(root, backup, scan);
            var originals = Read(backup);
            Check(originals.Count == 6 && originals.ContainsKey("Pending/config.json") &&
                originals.ContainsKey("DupA/config.json"), "Private backup coverage");
            foreach (var (name, bytes) in originals)
                Check(File.ReadAllBytes(Path.Combine(root, name)).SequenceEqual(bytes), "Original byte fidelity");
            ConfigArchive.Export(root, bundle, selection.Selected);
            var exported = Read(bundle);
            Check(exported.Count == 2 && exported.ContainsKey("Beta/config.json"), "Bundle selection");
            var output = exported["Group/Alpha/config.json"];
            using var json = JsonDocument.Parse(output);
            Check(json.RootElement.GetProperty("Keep").GetInt32() == 42 &&
                !json.RootElement.GetProperty("Nested").TryGetProperty("ApiKey", out _) &&
                !Encoding.UTF8.GetString(output).Contains("private"), "Sanitized JSON");
            new ZipSnapshotSource().Read(bundle);
            var previous = Path.Combine(temp.FullName, "previous.zip");
            using (var zip = ZipFile.Open(previous, ZipArchiveMode.Create))
                foreach (var path in new[] { "GROUP/alpha/config.json", "Gone/config.json", "Pending/config.json" })
                {
                    using var writer = new StreamWriter(zip.CreateEntry(path).Open());
                    writer.Write("{Keep:0}");
                }
            selection.SelectVisible("Alpha", false);
            var reference = new PreviousBundle(new ZipSnapshotSource().Read(previous), selection.Rows);
            Check(reference.EligibleCount == 1 && reference.OutsideCount == scan.Count - 2 &&
                reference.Missing.Single() == "Gone/config.json" && reference.Blocked.Single().Path == "Pending/config.json" &&
                selection.Selected.Single().Id == "b", "Preview missing and blocked rows without changing selection");
            Check(selection.Filter("", membership: reference.Contains).Length == 2 &&
                selection.Filter("Alpha", membership: row => !reference.Contains(row)).Length == 0,
                "ZIP membership includes blocked matches and intersects search");
            selection.ApplyPrevious(reference, replace: false);
            Check(selection.Selected.Count() == 2, "Add eligible ZIP matches without clearing Beta");
            selection.ApplyPrevious(reference, replace: true);
            Check(selection.Selected.Single().Id == "a", "Replace selections across all rows");
            var fresh = Path.Combine(temp.FullName, "fresh.zip");
            ConfigArchive.Export(root, fresh, selection.Selected);
            using var current = JsonDocument.Parse(Read(fresh).Single().Value);
            Check(current.RootElement.GetProperty("Keep").GetInt32() == 42, "Use current values after ZIP selection");
            selection.SelectVisible("Beta", true, membership: row => !reference.Contains(row));
            Check(selection.Selected.Count() == 2, "Bulk selection preserves hidden ZIP matches");
            var prior = File.ReadAllBytes(bundle);
            Reject<IOException>(() => ConfigArchive.Backup(root, bundle, scan));
            Check(File.ReadAllBytes(bundle).SequenceEqual(prior), "No overwrite");
            Reject<InvalidOperationException>(() => ConfigArchive.Export(root, failed, []));
            Reject<InvalidOperationException>(() => ConfigArchive.Export(root, failed, scan));
            File.WriteAllText(beta, "{x:2}", new UTF8Encoding(true));
            Reject<InvalidOperationException>(() => ConfigArchive.Export(root, failed, selection.Selected));
            Reject<InvalidOperationException>(() => ConfigArchive.Backup(root, failed, scan));
            File.WriteAllBytes(beta, originals["Beta/config.json"]);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(alpha)!, "manifest.json"), "{UniqueID:'other'}");
            Reject<InvalidOperationException>(() => ConfigArchive.Export(root, failed, selection.Selected));
            Check(!File.Exists(failed) && !Directory.EnumerateFiles(temp.FullName, "*.tmp").Any(),
                "No partial ZIP after failed writes");
            selection.Update(root, first);
            Check(selection.Selected.Single().Id == "b", "Clear newly blocked entries");
            selection.Update("different", scan);
            Check(!selection.Selected.Any(), "Clear selection on folder change");
            Console.WriteLine("Private backup, bundle filtering, selection and stale input checks passed.");
        }
        finally { temp.Delete(recursive: true); }
    }
}
