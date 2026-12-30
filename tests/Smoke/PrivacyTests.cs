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
            Add("Custom", "custom", "{nested:{apikey:'test'}, farms:['private farm'],publicName:'Private Farm'}");
            var custom = ModScanner.Scan(root, store.Current(), exclusions: exclusions).Single(i => i.Id == "custom");
            var filtered = Encoding.UTF8.GetString(custom.BundleBytes());
            Check(custom.Eligible && custom.ExcludedPaths.Count == 2 && !filtered.Contains("test")
                && !filtered.Contains("private farm") && filtered.Contains("Private Farm")
                && Encoding.UTF8.GetString(custom.OriginalBytes()).Contains("private farm"), "Custom export exclusions");
            var previous = new Snapshot();
            previous.Add(custom.Path, "{nested:{ApiKey:'old'}, farms:['private farm'],publicName:'Private Farm'}"u8.ToArray());
            Check(Changelog.Compare([custom], previous).Single().Settings.Count == 0,
                "Custom exclusions protect both sides of comparisons");
            Console.WriteLine("Mod scanner, privacy review, exclusions and legacy decisions passed.");
        }
        finally { temp.Delete(recursive: true); }
    }
}
