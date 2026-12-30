using System.IO.Compression;
using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class ZipSnapshotSource : ISnapshotSource
{
    public Snapshot Read(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var archive = ZipFile.OpenRead(path);
        var result = new Snapshot();
        var count = 0;
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = entry.FullName.Replace('\\', '/');
            if (!name.EndsWith("/config.json", StringComparison.OrdinalIgnoreCase)) continue;
            if (name.Contains(':') || name.Any(char.IsControl) ||
                name.Split('/').Any(segment => segment is "" or "." or ".."))
                throw new InvalidDataException("Invalid configuration path.");
            if (++count > 10_000 || entry.Length is < 0 or > 16_000_000 ||
                (total += entry.Length) > 128_000_000)
                throw new InvalidDataException("Configuration archive limit exceeded.");

            using var input = entry.Open();
            var bytes = new byte[(int)entry.Length];
            for (var offset = 0; offset < bytes.Length;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var read = input.Read(bytes, offset, Math.Min(65536, bytes.Length - offset));
                if (read == 0) throw new InvalidDataException("Truncated configuration.");
                offset += read;
            }
            if (input.ReadByte() != -1) throw new InvalidDataException("Unexpected configuration length.");
            result.Add(name, bytes);
        }
        if (count == 0) throw new InvalidDataException("No mod-folder/config.json entries found.");
        return result;
    }
}
