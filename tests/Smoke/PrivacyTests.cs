using System.Text;
using System.Text.Json;
using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;

internal static class PrivacyTests
{
    private static void Check(bool ok, string test)
    {
        if (!ok) throw new InvalidOperationException(test);
    }

    private static void Blocked(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Expected privacy block.");
    }

    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Evermore review ");
        try
        {
            var root = Path.Combine(temp.FullName, "Mods");
            var settings = Directory.CreateDirectory(Path.Combine(temp.FullName, "Settings")).FullName;
            var store = new ReviewStore(settings);
            void Add(string folder, string id, string data)
            {
                var path = Directory.CreateDirectory(Path.Combine(root, folder)).FullName;
                File.WriteAllText(Path.Combine(path, "manifest.json"), $"{{uniqueid:'{id}'}}");
                File.WriteAllText(Path.Combine(path, "config.json"), data);
            }
            const string secret = "{ApiKey:'abc',Nested:{Username:'host'},DiscordURL:'https://discord.gg/deuwBNeefa',SecretNotesType:'abc'}";
            Add("Alpha", "Example.Mod", secret);
            Add("Safe", "safe", "{StarToken:'true',token:false,link:'https://github.com/example/mod'}");
            Add("Unsafe", "unsafe", "{url:'https://discord.gg.evil.com/a',files:['/home/user/file']}");
            Add("Webhook", "hook", "{links:['https://example.org','https://discord.com/api/webhooks/abc']}");
            Add("Dup1", "duplicate", "{}");
            Add("Dup2", "duplicate", "{}");
            Add("Internal", "SMAPI.internal", "{}");
            Add("Missing", "", "{}");
            Add("Broken", "broken", "{a:1,a:2}");
            var scan = ModScanner.Scan(root, store.Current()).ToDictionary(x => x.Name);
            Check(scan.Count == 9 && scan["Safe"].Status == ConfigStatus.Ready &&
                scan["Unsafe"].Status == ConfigStatus.Review && scan["Unsafe"].Findings.Length == 2 &&
                scan["Webhook"].Status == ConfigStatus.Sensitive, "Privacy classifications");
            Check(scan.Values.Count(i => i.Status == ConfigStatus.Invalid) == 3 &&
                scan.Values.Count(i => i.Status == ConfigStatus.Duplicate) == 2, "Manifest and duplicate validation");
            Blocked(() => scan["Dup1"].BundleBytes());
            var item = scan["Alpha"];
            Check(item.Status == ConfigStatus.Sensitive && item.Findings.Length == 2, "Legacy findings");
            Blocked(() => item.BundleBytes());
            var edits = item.Findings.ToDictionary(f => f.Fingerprint, _ => Decision.Include);
            Blocked(() => store.Apply(item, edits, true));
            Blocked(() => store.Apply(item, new Dictionary<string, Decision>(), true));
            Check(store.Current().Count == 0, "No partial edits");
            foreach (var finding in item.Findings) edits[finding.Fingerprint] = Decision.Exclude;
            store.Apply(item, edits, true);
            var persisted = File.ReadAllText(Path.Combine(settings, "v2", "rules.json"));
            Check(!persisted.Contains("ApiKey") && !persisted.Contains("host"), "Rule privacy");
            ModConfig Rescan(ReviewStore rules) => ModScanner.Scan(root, rules.Current()).Single(i => i.Name == "Alpha");
            var reviewed = Rescan(new ReviewStore(settings));
            Check(reviewed.Status == ConfigStatus.Reviewed &&
                Encoding.UTF8.GetString(reviewed.OriginalBytes()) == secret, "Preserve original bytes");
            using var sanitized = JsonDocument.Parse(reviewed.BundleBytes());
            var json = sanitized.RootElement;
            Check(!json.TryGetProperty("ApiKey", out _) && !json.GetProperty("Nested").TryGetProperty("Username", out _)
                && json.TryGetProperty("DiscordURL", out _) && json.TryGetProperty("SecretNotesType", out _),
                "Nested exclusion");
            foreach (var finding in item.Findings) edits[finding.Fingerprint] = Decision.Include;
            store.Apply(reviewed, edits, false, confirmedSensitive: true);
            Check(Rescan(store).Eligible && !Rescan(new ReviewStore(settings)).Eligible, "Session-only override");
            Add("Alpha", "Example.Mod", "{ApiKey:'changed'}");
            Check(Rescan(store).Status == ConfigStatus.Sensitive, "Changed value requires review");

            const string fingerprint = "x6lHLm3TbSZcrKuSFl3sKEAuF4a+o9r1QnED92pVarU=";
            var legacy = Path.Combine(temp.FullName, "rules.json");
            var fixture = "{\"" + fingerprint + "\":\"Exclude\"}";
            File.WriteAllText(legacy, fixture);
            var migrated = new ReviewStore(temp.FullName);
            var config = new ModConfig(@"C:\Mods", "Alpha/config.json", "{UniqueID:'Example.Mod'}"u8.ToArray(),
                "{ApiKey:'abc'}"u8.ToArray(), migrated.Current());
            Check(config.Status == ConfigStatus.Reviewed && Encoding.UTF8.GetString(config.BundleBytes()) == "{}",
                "Legacy fingerprint");
            migrated.Apply(config, new Dictionary<string, Decision> { [fingerprint] = Decision.Exclude }, false);
            Check(File.ReadAllText(legacy) == fixture && new ReviewStore(temp.FullName).Current().Count == 0,
                "Do not overwrite or reimport cleared legacy rules");
            var exclusionsPath = Path.Combine(settings, "custom.json");
            new ExportRules(["ApiKey"], ["private farm"]).Save(exclusionsPath);
            var exclusions = ExportRules.Load(exclusionsPath).Compile();
            Add("Custom", "custom", "{nested:{apikey:'test'}, farms:[['private farm']],publicName:'Hi PRIVATE Farm!',keep:true}");
            ModConfig Custom() => ModScanner.Scan(root, store.Current(), exclusions: exclusions).Single(i => i.Id == "custom");
            var custom = Custom();
            Check(!custom.Eligible && custom.Findings.Length == 3 &&
                custom.Findings.Count(f => f.Reason.Contains("Custom private value")) == 2 &&
                custom.Findings.Any(f => f.Reason.Contains("Custom private key") && f.Sensitive),
                "Custom keys and case-insensitive substrings must block export until reviewed");
            Blocked(() => custom.BundleBytes());
            var export = Path.Combine(temp.FullName, "bundle.zip");
            Blocked(() => ConfigArchive.Export(root, export, [custom]));
            Check(!File.Exists(export), "Pending custom findings must not produce an archive");
            var greeting = custom.Findings.Single(f => f.Path == "publicName");
            var one = new Dictionary<string, Decision> { [greeting.Fingerprint] = Decision.Include };
            Blocked(() => store.Apply(custom, one, true));
            store.Apply(custom, one, true, confirmedSensitive: true);
            Check(!Custom().Eligible && Custom().Findings.Single(f => f.Path == "publicName").Decision == Decision.Include,
                "Review one finding while keeping the rest pending");
            var choices = custom.Findings.ToDictionary(f => f.Fingerprint, _ => Decision.Exclude);
            store.Apply(custom, choices, true);
            custom = Custom();
            using var filtered = JsonDocument.Parse(custom.BundleBytes());
            Check(filtered.RootElement.GetProperty("keep").GetBoolean() &&
                filtered.RootElement.EnumerateObject().Count() == 2 &&
                Encoding.UTF8.GetString(custom.OriginalBytes()).Contains("private farm"), "Reviewed custom exclusions");
            var previous = new Snapshot();
            previous.Add(custom.Path, "{nested:{ApiKey:'old'}, farms:['private farm'],publicName:'Private Farm',keep:true}"u8.ToArray());
            Check(Changelog.Compare([custom], previous).Single().Settings.Count == 0,
                "Custom exclusions protect both sides of comparisons");
            store.Apply(custom, one, false, confirmedSensitive: true);
            using var included = JsonDocument.Parse(Custom().BundleBytes());
            Check(included.RootElement.GetProperty("publicName").GetString() == "Hi PRIVATE Farm!" &&
                Changelog.Compare([Custom()], previous).Single().Settings.Count == 0,
                "Explicit Include keeps the value in the bundle but hides it in comparisons");
            ConfigArchive.Export(root, export, [Custom()]);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(export))
            using (var stream = zip.GetEntry(custom.Path)!.Open())
            using (var document = JsonDocument.Parse(stream))
            {
                var result = document.RootElement;
                Check(result.GetProperty("publicName").GetString() == "Hi PRIVATE Farm!" &&
                    !result.TryGetProperty("farms", out _) && !result.GetProperty("nested").TryGetProperty("apikey", out _),
                    "Only explicitly included matches reach the ZIP");
            }
            Check(Changelog.CompareArchives(previous, new ZipSnapshotSource().Read(export), exclusions)
                .Single().Settings.Count == 0, "ZIP comparisons hide custom substrings on both sides");
            Check(store.IsSessionOnly(greeting.Fingerprint) && !new ReviewStore(settings).Current().ContainsKey(greeting.Fingerprint),
                "Show session-only choices separately");
            store.Reset(greeting.Fingerprint);
            Check(!Custom().Eligible && Custom().Findings.Count(f => f.Decision == Decision.Pending) == 1,
                "Reset a single decision");
            store.ResetAll();
            Check(store.Current().Count == 0 && new ReviewStore(settings).Current().Count == 0,
                "Reset all remembered and session choices");
            Add("Custom", "custom", "{publicName:'Welcome, Private Farm!'}");
            Check(Custom().Status == ConfigStatus.Review, "Custom string alone blocks export");
            var beforeEdit = Custom();
            store.Apply(beforeEdit, beforeEdit.Findings.ToDictionary(f => f.Fingerprint, _ => Decision.Exclude), true);
            Add("Custom", "custom", "{publicName:'Hello Private farm!'}");
            Check(!Custom().Eligible, "Changed custom match needs fresh review");
            Add("Custom", "custom", "{publicName:'Hello Farmer!'}");
            Check(Custom().Status == ConfigStatus.Ready, "Editing away the match clears the block");
            Add("Custom", "custom", "{Username:'Hello Private Farm!'}");
            var builtIn = ModScanner.Scan(root, store.Current()).Single(i => i.Id == "custom");
            store.Apply(builtIn, builtIn.Findings.ToDictionary(f => f.Fingerprint, _ => Decision.Include), true);
            Check(!Custom().Eligible, "Built-in approval cannot bypass a newly matching custom rule");
            Console.WriteLine("Mod scanner, privacy review, exclusions and legacy decisions passed.");
        }
        finally { temp.Delete(recursive: true); }
    }
}
