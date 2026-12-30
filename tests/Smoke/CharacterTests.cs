using System.Text;
using System.Text.Json;
using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;

internal static class CharacterTests
{
    private const string Key = "Farmer's <name> & 家 🌷";
    private const string Phrase = "O'Brien & <Rose> + café 家 🌷";
    private const string Value = Phrase + " \"pink\" \\folder\\u0027\n\t";
    private const string Source = """
        {"Farmer's <name> & 家 🌷":"old","literal":"\\u0022","amount":1.234567890123456789,"flags":[true,null]}
        """;

    public static void Run()
    {
        var failures = new List<string>();
        void Check(bool ok, string name)
        {
            if (!ok) failures.Add(name);
        }

        var draft = new SettingsDraft(Source);
        var field = draft.Fields.Single(f => f.Label == Key);
        field.Value = Value;
        var visual = draft.Render();
        var formatted = JsonEditorText.ForSave(JsonEditorText.ForDisplay(visual));
        foreach (var (route, text) in new[] { ("Edit settings", visual), ("Edit JSON", formatted) })
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            Check(root.GetProperty(Key).GetString() == Value, $"{route}: exact decoded key and value");
            Check(text.Contains(Key) && text.Contains(Phrase), $"{route}: readable text");
            Check(root.GetProperty("literal").GetString() == @"\u0022", $"{route}: literal escape");
            Check(root.GetProperty("amount").GetRawText() == "1.234567890123456789", $"{route}: numeric precision");
            Check(root.GetProperty("flags").GetRawText().Contains("null"), $"{route}: array and null");
        }
        const string relaxed = """{ /* note */ "Name": "O'Brien", }""";
        Check(JsonEditorText.ForDisplay(relaxed) == relaxed, "Preserve comments and trailing commas");
        field.Reset();
        Check(draft.Render() == Source, "Undo preserves the original bytes");

        const string path = "Farmer's Mod/config.json";
        var before = new Snapshot();
        var after = new Snapshot();
        before.Add(path, Encoding.UTF8.GetBytes(Source));
        after.Add(path, Encoding.UTF8.GetBytes(visual));
        var rows = Changelog.CompareArchives(before, after, ExportExclusions.Empty);
        var diff = rows.Single().Settings.Single();
        Check(diff.Key == Key && JsonSerializer.Deserialize<string>(diff.After) == Value, "Decoded diff");
        var report = Changelog.Markdown("Farmer's.zip", "Current.zip", rows, [path]);
        Check(report.Contains("Farmer's.zip") && report.Contains(Key), "Markdown names and keys");
        Check(report.Contains(Phrase), "Markdown apostrophes, HTML punctuation and Unicode");
        Check(report.Contains(diff.After), "Markdown keeps the original JSON quoting and backslashes");
        Check(Audit.Markdown(Audit.Compare(before, after)).Contains(Key), "Audit paths and pointers");

        var special = Changelog.Markdown("old.zip", null,
            [new ModChange(path, "Test", path, false, [new SettingChange("a|b", "x\ny", "code" + (char)96 + "span")])], [path]);
        Check(!special.Contains("a|b") && !special.Contains("x\ny") && !special.Contains(@"\u0060")
            && !special.Contains(@"\u007c"), "Markdown delimiters stay readable without breaking the table");

        var samples = Enumerable.Range(0, 128).Select(code => ((char)code).ToString())
            .Concat(["👩‍🌾", "e\u0301", "中文", "नमस्ते", "العربية", "Ж", "∞", "🌷", "\u0085", "\u2028", "\u2029",
                @"\u0027", @"\u0022", @"\n", @"\\", "  padded  ", "&#39;", "x|y", ""]);
        foreach (var sample in samples)
        {
            var key = "Key" + sample;
            var input = JsonSerializer.Serialize(new Dictionary<string, string> { [key] = "before" });
            var edit = new SettingsDraft(input);
            edit.Fields.Single().Value = sample;
            var saved = JsonEditorText.ForSave(JsonEditorText.ForDisplay(edit.Render()));
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(saved)!;
            var code = Convert.ToHexString(Encoding.UTF8.GetBytes(sample));
            Check(parsed.Count == 1 && parsed.TryGetValue(key, out var value) && value == sample, $"Round trip UTF-8 {code}");
            if (!sample.Any(char.IsControl) && sample.IndexOfAny(['\u2028', '\u2029', '"', '\\']) < 0)
                Check(saved.Contains("\"" + sample + "\""), $"Printable JSON UTF-8 {code}");
        }

        const string escapedSource = """{"Farmer\u0027s":"O\u0027Brien","literal":"\\u0027"}""";
        var displayed = JsonEditorText.ForDisplay(escapedSource);
        Check(displayed.Contains("Farmer's") && displayed.Contains("O'Brien") && displayed.Contains(@"\\u0027"),
            "Decode JSON once without replacing literal escape text");
        const string commented = "{/* retained */ \"note\":\"A\u2028B\u0085C\u2029D\"}\n";
        Check(JsonEditorText.ForSave(JsonEditorText.ForDisplay(commented)) == commented.TrimEnd('\n') + Environment.NewLine,
            "Preserve Unicode line separators inside relaxed JSON strings");
        var temp = Directory.CreateTempSubdirectory("Evermore characters ");
        try
        {
            var root = Path.Combine(temp.FullName, "Mods");
            var file = Path.Combine(root, path);
            var dir = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(Path.Combine(dir.FullName, "manifest.json"), """{"UniqueID":"test.chars"}""");
            File.WriteAllText(file, Source);
            ModConfig Scan() => ModScanner.Scan(root, new Dictionary<string, Decision>()).Single();
            foreach (var text in new[] { visual, formatted })
            {
                var plan = RestorePlan.PrepareEdit(root, Scan(), text, temp.FullName, () => null);
                plan.Execute();
                Check(plan.BackupVerified && File.ReadAllText(file) == text, "Verified edit writes expected text");
                var live = Scan();
                var liveReport = Changelog.Markdown("old.zip", Changelog.Compare([live], before), [live]);
                Check(liveReport.Contains(Phrase), "Live changelog readability");
                var zip = Path.Combine(temp.FullName, Guid.NewGuid() + ".zip");
                ConfigArchive.Export(root, zip, [live]);
                var exported = Changelog.CompareArchives(before, new ZipSnapshotSource().Read(zip), ExportExclusions.Empty);
                var change = exported.Single().Settings.Single(c => c.Key == Key);
                Check(JsonSerializer.Deserialize<string>(change.After) == Value, "Exported ZIP value");
            }
        }
        finally { temp.Delete(recursive: true); }

        if (failures.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, failures.Distinct()));
        Console.WriteLine("Character fidelity passed for both editors, saves, exports, audits and changelogs.");
    }
}
