using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class RestorePlan
{
    private sealed record Target(ModConfig Item, byte[] Replacement, string Destination);
    private readonly List<Target> targets = [];
    private readonly string root;
    private readonly Func<string?> detect;
    private bool started;
    public string BackupPath { get; }
    public string JournalPath => BackupPath + ".progress.txt";
    public IEnumerable<string> Paths => targets.Select(t => t.Item.Path);
    public int Count => targets.Count;
    public int Completed { get; private set; }
    public bool BackupVerified { get; private set; }

    private RestorePlan(string folder, string backupDirectory, Func<string?> detectSteam)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        detect = detectSteam;
        BackupPath = Path.Combine(backupDirectory,
            $"Evermore-before-{DateTime.Now:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.zip");
    }

    public static RestorePlan Prepare(string folder, string archive, Func<string?> detectSteam,
        CancellationToken token = default)
    {
        var plan = new RestorePlan(folder, Path.GetDirectoryName(Path.GetFullPath(archive))!, detectSteam);
        var scan = ModScanner.Scan(plan.root, new Dictionary<string, Decision>(), token)
            .Where(i => i.Status != ConfigStatus.Invalid).ToDictionary(i => i.Path, StringComparer.OrdinalIgnoreCase);
        var destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var steam = new Lazy<string?>(detectSteam);
        foreach (var (name, bytes) in ZipSnapshotSource.Entries(archive, token))
        {
            if (!scan.TryGetValue(name, out var item)) continue;
            if (!Snapshot.IsValid(bytes)) throw new InvalidDataException("Invalid matching config in ZIP.");
            if (item.OriginalBytes().AsSpan().SequenceEqual(bytes)) continue;
            var target = plan.Resolve(item, steam);
            if (!destinations.Add(target)) throw new InvalidDataException("Multiple configs share one target.");
            plan.targets.Add(new(item, bytes, target));
        }
        return plan;
    }

    public static RestorePlan PrepareEdit(string folder, ModConfig item, string json,
        string backupDirectory, Func<string?> detectSteam)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);
        if (bytes.Length > 16_000_000 || !Snapshot.IsValid(bytes))
            throw new InvalidDataException("Expected one JSON object with unique keys within 16 MB.");
        if (item.Status is ConfigStatus.Invalid or ConfigStatus.Duplicate ||
            !item.Path.EndsWith("/config.json", StringComparison.OrdinalIgnoreCase) ||
            item.Path.Contains(':') || item.Path.Contains('\\') ||
            item.Path.Split('/').Any(segment => segment is "" or "." or ".."))
            throw new InvalidDataException("Invalid edit target.");
        var plan = new RestorePlan(folder, Path.GetFullPath(backupDirectory), detectSteam);
        var destination = plan.Resolve(item, new Lazy<string?>(detectSteam));
        plan.targets.Add(new(item, bytes, destination));
        return plan;
    }

    private string Resolve(ModConfig item, Lazy<string?> steam)
    {
        var path = Path.Combine(root, item.Path.Replace('/', Path.DirectorySeparatorChar));
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(path)!); dir != null; dir = dir.Parent)
        {
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Restore through linked directories is blocked.");
            if (dir.FullName.Equals(root, StringComparison.OrdinalIgnoreCase)) break;
        }
        if (!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return path;
        if (!root.Equals(steam.Value, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Linked configs require the detected Steam Mods folder.");
        var target = File.ResolveLinkTarget(path, returnFinalTarget: true);
        if (target is not FileInfo || !target.Exists ||
            !target.Name.Equals("config.json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid linked configuration target.");
        return target.FullName;
    }

    private void Validate(Target target, Lazy<string?> steam)
    {
        if (!target.Destination.Equals(Resolve(target.Item, steam), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("A restore target changed.");
        var manifest = Path.Combine(Path.GetDirectoryName(Path.Combine(root, target.Item.Path))!, "manifest.json");
        using var stream = File.OpenRead(manifest);
        if (stream.Length > 16_000_000 || !target.Item.MatchesManifest(stream))
            throw new InvalidDataException("Manifest changed.");
    }

    private void VerifyBackup(CancellationToken token)
    {
        var expected = targets.ToDictionary(t => t.Item.Path, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, bytes) in ZipSnapshotSource.Entries(BackupPath, token))
            if (!expected.Remove(name, out var target) || !bytes.AsSpan().SequenceEqual(target.Item.OriginalBytes()))
                throw new InvalidDataException("Backup verification failed.");
        if (expected.Count != 0) throw new InvalidDataException("Incomplete backup.");
        BackupVerified = true;
    }

    public static bool GameRunning()
    {
        foreach (var name in new[] { "Stardew Valley", "StardewValley", "StardewModdingAPI" })
        {
            var matches = System.Diagnostics.Process.GetProcessesByName(name);
            foreach (var process in matches) process.Dispose();
            if (matches.Length > 0) return true;
        }
        return false;
    }

    public void Execute(CancellationToken token = default, Action<int>? progress = null)
    {
        if (started || Count == 0) throw new InvalidOperationException("No pending restore plan.");
        if (GameRunning()) throw new InvalidOperationException("Close Stardew Valley before writing.");
        started = true;
        token.ThrowIfCancellationRequested();
        var steam = new Lazy<string?>(detect);
        foreach (var target in targets) Validate(target, steam);
        ConfigArchive.Backup(root, BackupPath, targets.Select(t => t.Item));
        using var guard = File.OpenRead(BackupPath);
        VerifyBackup(token);

        using var log = new FileStream(JournalPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(log);
        void Record(string message)
        {
            writer.WriteLine(message);
            writer.Flush();
            log.Flush(flushToDisk: true);
        }
        writer.WriteLine("Restore plan in write order:");
        foreach (var path in Paths) writer.WriteLine(path);
        Record("Verified backup. Entries without a DONE record require inspection.");
        foreach (var target in targets)
        {
            token.ThrowIfCancellationRequested();
            Validate(target, steam);
            if (GameRunning()) throw new InvalidOperationException("Close Stardew Valley before restoring.");
            var original = target.Item.OriginalBytes();
            using (var file = new FileStream(target.Destination, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (file.Length != original.Length || !ConfigArchive.Matches(file, original))
                    throw new InvalidDataException("Config changed after scanning.");
                Record("START " + target.Item.Path);
                // Keep file identity for Vortex hard links. Recover the current file on a write error.
                try { ReplaceContents(file, target.Replacement); }
                catch (IOException)
                {
                    ReplaceContents(file, original);
                    throw;
                }
            }
            Completed++;
            Record("DONE " + target.Item.Path);
            progress?.Invoke(Completed);
        }
        Record("COMPLETE");
    }

    private static void ReplaceContents(FileStream file, byte[] bytes)
    {
        file.Position = 0;
        file.Write(bytes);
        file.SetLength(bytes.Length);
        file.Flush(flushToDisk: true);
        file.Position = 0;
        if (file.Length != bytes.Length || !ConfigArchive.Matches(file, bytes))
            throw new IOException("Could not verify the restored contents.");
    }
}
