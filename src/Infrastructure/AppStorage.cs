namespace Evermore.ConfigManager.Infrastructure;

public static class AppStorage
{
    public static string Root => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Evermore");

    public static void Migrate(string root)
    {
        var old = Path.Combine(root, "v2");
        if (!Directory.Exists(old)) return;
        RejectLink(old);
        var backups = Path.Combine(old, "Backups");
        if (Directory.Exists(backups))
        {
            RejectLink(backups);
            var target = Path.Combine(root, "Backups");
            if (Directory.Exists(target))
            {
                RejectLink(target);
                target = Path.Combine(target, $"Imported-{Guid.NewGuid():N}");
            }
            Directory.Move(backups, target);
        }

        // The versioned settings were active even when older root files existed.
        // Consume each source once so a retry cannot replay a completed move.
        foreach (var name in new[] { "appearance.txt", "mods-folder.txt", "rules.json", "export-exclusions.json" })
        {
            var source = Path.Combine(old, name);
            if (!File.Exists(source)) continue;
            RejectLink(source);
            var target = Path.Combine(root, name);
            if (File.Exists(target))
            {
                RejectLink(target);
                File.Replace(source, target, $"{target}.{Guid.NewGuid():N}.bak");
            }
            else File.Move(source, target);
        }
        if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old);
    }

    private static void RejectLink(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Cannot migrate linked application data.");
    }
}
