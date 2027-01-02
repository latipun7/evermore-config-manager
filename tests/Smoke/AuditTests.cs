using System.Diagnostics;
using System.IO.Compression;
using Evermore.ConfigManager.Core;
using Evermore.ConfigManager.Infrastructure;

internal static class AuditTests
{
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }

    private static void Write(string path, params (string Name, string Json)[] entries)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, json) in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(json);
        }
    }

    public static void Run(string[] args)
    {
        var directory = Directory.CreateTempSubdirectory("Evermore audit ");
        string FileIn(string name) => Path.Combine(directory.FullName, name);
        try
        {
            var before = FileIn("before.zip");
            var after = FileIn("after.zip");
            Write(before, ("Alpha/config.json", "{key:{x:null},a:[1],'~/':0,Token:'sample-secret'}"),
                ("Beta/config.json", "{a:1,b:2}"), ("Gone/config.json", "{}"), ("Bad/config.json", "{}"));
            Write(after, ("Alpha/config.json", "{key:{},a:[2],'~/':1,Token:'changed-secret'}"),
                ("beta\\CONFIG.JSON", "/* comment */ {b:2,a:1} // ok"), ("Fresh/config.json", "{}"),
                ("Bad/config.json", "{x:1,x:2}"), ("ignored.txt", "ignored"));
            var source = new ZipSnapshotSource();
            var rows = Audit.Compare(source.Read(before), source.Read(after));
            Check(rows.Select(r => r.Status).SequenceEqual([AuditStatus.Modified, AuditStatus.Invalid,
                AuditStatus.Identical, AuditStatus.Added, AuditStatus.Removed]), "Legacy status order");
            Check(rows[0].Pointers.SequenceEqual(["/Token", "/a", "/key/x", "/~0~1"]), "JSON pointers");
            var report = Audit.Markdown(rows);
            Check(!report.Contains("secret") && report.Contains("/Token"), "Report privacy");

            var invalid = FileIn("invalid.zip");
            Write(invalid, ("a/config.json", "{} {}"), ("b/config.json", "[]"), ("c/config.json", ""));
            Check(Audit.Compare(source.Read(invalid), source.Read(after)).Count(r => r.Status == AuditStatus.Invalid)
                == 4, "Invalid documents take precedence");
            var dates = FileIn("dates.zip");
            Write(dates, ("a/config.json", "{d:'2020-01-01T00:00:00Z'}"));
            var other = FileIn("other.zip");
            Write(other, ("a/config.json", "{d:'2020-01-01T00:00:00.000Z'}"));
            Check(Audit.Compare(source.Read(dates), source.Read(other)).Single().Status == AuditStatus.Modified,
                "Date strings must remain distinct");

            void Reject(string file)
            {
                try { source.Read(file); }
                catch (InvalidDataException) { return; }
                throw new InvalidOperationException("Expected invalid archive");
            }
            var index = 0;
            foreach (var name in new[] { "../config.json", "/config.json", "a//config.json", "C:/config.json",
                "a/./config.json", "a\n/config.json", "config.json", "readme.txt" })
            {
                var file = FileIn($"unsafe{index++}.zip");
                Write(file, (name, "{}"));
                Reject(file);
            }
            var duplicate = FileIn("duplicate.zip");
            Write(duplicate, ("one/config.json", "{}"), ("ONE\\config.json", "{}"));
            Reject(duplicate);
            var output = FileIn("report.md");
            var command = new ZipAuditCommand(source);
            Check(command.Run(["--audit"], TextWriter.Null) == 2, "Usage");
            Check(command.Run(["--audit", duplicate, after, output], TextWriter.Null) == 1 &&
                !File.Exists(output), "No report on failure");
            Check(command.Run(["--audit", before, after, output], TextWriter.Null) == 0, "Report creation");
            Check(command.Run(["--audit", after, before, output], TextWriter.Null) == 1 &&
                File.ReadAllText(output) == report, "Refuse overwrite");

            if (args is ["--desktop", var executable])
            {
                using var help = Process.Start(new ProcessStartInfo(executable)
                {
                    ArgumentList = { "--help" },
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                })!;
                var outputText = help.StandardOutput.ReadToEndAsync();
                var errors = help.StandardError.ReadToEndAsync();
                if (!help.WaitForExit(10000))
                {
                    help.CloseMainWindow();
                    throw new InvalidOperationException("--help should print usage and exit without opening the desktop.");
                }
                var usage = outputText.GetAwaiter().GetResult();
                Check(help.ExitCode == 0 && errors.GetAwaiter().GetResult().Length == 0 &&
                    usage.Contains("Evermore.ConfigManager.exe") && usage.Contains("--help") &&
                    usage.Contains("--detect") && usage.Contains("--audit before.zip after.zip report.md") &&
                    usage.Contains("--audit current.zip Mods report.md [previous.zip]") &&
                    !usage.Contains("--test-"), "Desktop CLI help");
                var cliReport = FileIn("desktop report.md");
                var start = new ProcessStartInfo(executable)
                {
                    ArgumentList = { "--audit", before, after, cliReport }
                };
                using var process = Process.Start(start)!;
                Check(process.WaitForExit(30000) && process.ExitCode == 0 &&
                    File.ReadAllText(cliReport) == report, "Desktop CLI");
                Console.WriteLine("Desktop CLI passed.");
            }
            CheckLive(directory.FullName, args);
            CheckLimits(FileIn("limits.zip"), source, Reject);
            Console.WriteLine("ZIP audit, privacy and limits passed.");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void CheckLive(string root, string[] args)
    {
        string Folder(string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        var settings = Folder("settings");
        var discovery = new ModsDiscovery(settings);
        var steam = Folder("Steam");
        var library = Folder("Custom Library");
        var game = Folder("Custom Library/steamapps/common/Custom Game");
        var mods = Folder("Custom Library/steamapps/common/Custom Game/Mods");
        File.WriteAllText(Path.Combine(Folder("Steam/config"), "libraryfolders.vdf"),
            $"\"path\" \"{library.Replace(@"\", @"\\")}\"");
        File.WriteAllText(Path.Combine(library, "steamapps", "appmanifest_413150.acf"),
            "\"installdir\" \"Custom Game\"");
        ModsLocation Resolve() => discovery.Resolve([], [steam]);
        Check(Resolve().Active == null, "Missing game executable");
        File.WriteAllText(Path.Combine(game, "Stardew Valley.exe"), "");
        Check(Resolve().Detected == mods && ModsDiscovery.Detect([game], []) == mods, "Steam discovery");
        var legacy = Folder("legacy");
        var preference = Path.Combine(settings, "mods-folder.txt");
        File.WriteAllText(preference, legacy);
        Check(Resolve().Active == legacy && Resolve().Detected == mods, "Legacy folder priority");
        var manual = Folder("manual");
        discovery.Save(manual);
        Check(Resolve().Active == manual && File.ReadAllText(preference) == manual,
            "Save the Mods folder directly under Evermore");
        var old = Folder("settings/v2");
        File.WriteAllText(Path.Combine(old, "mods-folder.txt"), legacy);
        File.WriteAllText(Path.Combine(old, "appearance.txt"), "4");
        File.WriteAllText(Path.Combine(old, "rules.json"), "{\"sample\":\"Exclude\"}");
        new ExportRules(["PrivateKey"], []).Save(Path.Combine(old, "export-exclusions.json"));
        File.WriteAllText(Path.Combine(Folder("settings/v2/Backups"), "restore.txt"), "original");
        AppStorage.Migrate(settings);
        Check(Resolve().Active == legacy && File.ReadAllText(Path.Combine(settings, "appearance.txt")) == "4" &&
            new ReviewStore(settings).Current()["sample"] == Decision.Exclude &&
            ExportRules.Load(Path.Combine(settings, "export-exclusions.json")).Keys.Single() == "PrivateKey" &&
            File.ReadAllText(Path.Combine(settings, "Backups", "restore.txt")) == "original" &&
            File.ReadAllText(Directory.GetFiles(settings, "mods-folder.txt.*.bak").Single()) == manual,
            "Migrate settings and backups while preserving displaced preferences");
        discovery.Save(manual);
        new ReviewStore(settings).ResetAll();
        AppStorage.Migrate(settings);
        Check(Resolve().Active == manual && new ReviewStore(settings).Current().Count == 0 &&
            !Directory.Exists(old), "Migration is repeatable without resurrecting cleared rules");
        Directory.Delete(manual);
        Check(Resolve().Active == mods, "Missing saved folder");
        discovery.Save(null);
        Check(Resolve().Active == mods && File.ReadAllText(preference) == "", "Reset the root preference");

        void Mod(string name, string? json = "{}")
        {
            var dir = Directory.CreateDirectory(Path.Combine(mods, name)).FullName;
            File.WriteAllText(Path.Combine(dir, "manifest.json"), "{}");
            if (json != null) File.WriteAllText(Path.Combine(dir, "config.json"), json);
        }
        Mod("group/Alpha", "{x:'private-value'}");
        Mod("Old");
        Mod("Extra");
        Mod("Invalid", "[");
        Mod("Parent", null);
        Mod("Parent/Nested");
        Mod(".hidden");
        Mod("smapi-internal");
        Mod("SMAPI");
        var current = Path.Combine(root, "current.zip");
        var previous = Path.Combine(root, "previous.zip");
        var output = Path.Combine(root, "live.md");
        Write(current, ("group/alpha/config.json", "{x:1}"), ("Missing/config.json", "{}"));
        Write(previous, ("Old/config.json", "{}"), ("Extra/config.json", "["));
        var zip = new ZipSnapshotSource();
        var active = new ModsSnapshotSource().Read(mods);
        var baseline = zip.Read(current);
        var rows = Audit.Verify(baseline, active, zip.Read(previous));
        Check(rows.Select(r => r.Status).SequenceEqual([AuditStatus.Unmanaged, AuditStatus.Modified,
            AuditStatus.Invalid, AuditStatus.Missing, AuditStatus.LegacyCandidate]), "Live classification");
        Check(Audit.Verify(baseline, active).Count(r => r.Status == AuditStatus.Unmanaged) == 2,
            "Live audit without previous ZIP");
        var command = new ZipAuditCommand(zip);
        Check(command.Run(["--audit", current, mods, output, previous], TextWriter.Null) == 0, "Live CLI");
        var report = File.ReadAllText(output);
        Check(report.Contains("Legacy candidate") && !report.Contains("private-value"), "Live report privacy");
        if (args is ["--desktop", var executable])
        {
            var destination = Path.Combine(root, "live desktop.md");
            using var process = Process.Start(new ProcessStartInfo(executable)
            {
                ArgumentList = { "--audit", current, mods, destination, previous }
            })!;
            Check(process.WaitForExit(30000) && process.ExitCode == 0 &&
                File.ReadAllText(destination) == report, "Live desktop CLI");
        }
        Console.WriteLine("Steam discovery, preferences and live verification passed.");
    }

    private static void CheckLimits(string path, ZipSnapshotSource source, Action<string> reject)
    {
        var padding = new byte[16_000_001];
        Array.Fill(padding, (byte)' ');
        padding[0] = (byte)'{';
        padding[1] = (byte)'}';
        void Generate(int count, int size, int extra = 0)
        {
            using var zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create);
            for (var i = 0; i < count; i++)
            {
                using var stream = zip.CreateEntry($"{i}/config.json", CompressionLevel.Fastest).Open();
                stream.Write(padding, 0, size);
            }
            if (extra > 0)
            {
                using var stream = zip.CreateEntry("extra/config.json").Open();
                stream.Write(padding, 0, extra);
            }
        }
        Generate(10_000, 2);
        source.Read(path);
        Generate(10_001, 2);
        reject(path);
        Generate(8, 16_000_000);
        source.Read(path);
        Generate(1, 16_000_001);
        reject(path);
        Generate(8, 16_000_000, 1);
        reject(path);
    }
}
