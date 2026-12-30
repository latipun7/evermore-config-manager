using System.IO.Compression;
using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class ZipSnapshotSource : ISnapshotSource
{
    public Snapshot Read(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var archive = ZipFile.OpenRead(path);
        var reader = new SnapshotReader(cancellationToken);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = entry.FullName.Replace('\\', '/');
            if (!name.EndsWith("/config.json", StringComparison.OrdinalIgnoreCase)) continue;
            if (name.Contains(':') || name.Any(char.IsControl) ||
                name.Split('/').Any(segment => segment is "" or "." or ".."))
                throw new InvalidDataException("Invalid configuration path.");
            using var input = entry.Open();
            reader.Add(name, input, entry.Length);
        }
        if (reader.Count == 0) throw new InvalidDataException("No mod-folder/config.json entries found.");
        return reader.Result;
    }
}
