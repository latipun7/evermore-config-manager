using System.IO.Compression;
using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class ZipSnapshotSource : ISnapshotSource
{
    public Snapshot Read(string path, CancellationToken cancellationToken = default)
    {
        var snapshot = new Snapshot();
        foreach (var (name, bytes) in Entries(path, cancellationToken)) snapshot.Add(name, bytes);
        return snapshot;
    }

    internal static IEnumerable<(string Name, byte[] Bytes)> Entries(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var archive = ZipFile.OpenRead(path);
        var reader = new SnapshotReader(cancellationToken);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = entry.FullName.Replace('\\', '/');
            if (!name.EndsWith("/config.json", StringComparison.OrdinalIgnoreCase)) continue;
            if (name.Contains(':') || name.Any(char.IsControl) ||
                name.Split('/').Any(segment => segment is "" or "." or ".."))
                throw new InvalidDataException("Invalid configuration path.");
            if (!names.Add(name)) throw new InvalidDataException("Duplicate configuration path.");
            using var input = entry.Open();
            yield return (name, reader.ReadBytes(input, entry.Length));
        }
        if (reader.Count == 0) throw new InvalidDataException("No mod-folder/config.json entries found.");
    }
}
