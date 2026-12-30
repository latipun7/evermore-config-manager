using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class ModsSnapshotSource : ISnapshotSource
{
    public static IEnumerable<string> ConfigFiles(string root, CancellationToken token = default)
    {
        var folders = new Stack<string>();
        folders.Push(root);
        while (folders.TryPop(out var parent))
        {
            token.ThrowIfCancellationRequested();
            foreach (var directory in Directory.EnumerateDirectories(parent))
            {
                token.ThrowIfCancellationRequested();
                var name = Path.GetFileName(directory);
                if (name.StartsWith('.') || name.Equals("SMAPI", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("smapi-internal", StringComparison.OrdinalIgnoreCase) ||
                    File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)) continue;
                if (!File.Exists(Path.Combine(directory, "manifest.json")))
                {
                    folders.Push(directory);
                    continue;
                }
                var file = Path.Combine(directory, "config.json");
                if (File.Exists(file)) yield return file;
            }
        }
    }

    public Snapshot Read(string path, CancellationToken cancellationToken = default)
    {
        var reader = new SnapshotReader(cancellationToken);
        foreach (var file in ConfigFiles(path, cancellationToken))
        {
            using var stream = File.OpenRead(file);
            reader.Add(Path.GetRelativePath(path, file).Replace('\\', '/'), stream, stream.Length);
        }
        return reader.Result;
    }
}
