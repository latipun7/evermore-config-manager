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
            CheckLimits(FileIn("limits.zip"), source, Reject);
            Console.WriteLine("ZIP audit, privacy and limits passed.");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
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
