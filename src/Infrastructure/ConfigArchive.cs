using System.IO.Compression;
using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public static class ConfigArchive
{
    public static void Backup(string root, string destination, IEnumerable<ModConfig> scan) =>
        Write(root, destination, scan.Where(item => item.Status != ConfigStatus.Invalid).ToArray(), false);

    public static void Export(string root, string destination, IEnumerable<ModConfig> selection,
        IReadOnlyDictionary<ModConfig, BundleReview>? reviews = null, bool requireReview = true) =>
        Write(root, destination, selection.ToArray(), true, reviews, requireReview);

    private static void Write(string root, string destination, ModConfig[] items, bool bundle,
        IReadOnlyDictionary<ModConfig, BundleReview>? reviews = null, bool requireReview = true)
    {
        if (items.Length == 0 || items.Length > 10_000 || (bundle && items.Any(item => !item.Eligible)))
            throw new InvalidOperationException("Invalid archive selection.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (!names.Add(item.Path) || !item.Path.EndsWith("/config.json", StringComparison.OrdinalIgnoreCase) ||
                item.Path.Any(char.IsControl) || item.Path.Contains('\\') || item.Path.Contains(':') ||
                item.Path.Split('/').Any(segment => segment is "" or "." or ".."))
                throw new InvalidDataException("Invalid archive path.");
        }

        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                long total = 0;
                foreach (var item in items)
                {
                    var bytes = !bundle ? item.OriginalBytes() : reviews == null
                        ? item.BundleBytes() : reviews[item].Render(item, requireReview);
                    if (bytes.Length > 16_000_000 || (total += bytes.Length) > 128_000_000)
                        throw new InvalidDataException("Archive size limit exceeded.");
                    using var output = zip.CreateEntry(item.Path).Open();
                    output.Write(bytes);
                }
            }

            // Only publish a completed ZIP after comparing its inputs with the scan.
            foreach (var item in items)
            {
                var path = Path.Combine(root, item.Path);
                using var manifest = File.OpenRead(Path.Combine(Path.GetDirectoryName(path)!, "manifest.json"));
                using var config = File.OpenRead(path);
                var original = item.OriginalBytes();
                if (manifest.Length > 16_000_000 || !item.MatchesManifest(manifest) ||
                    config.Length != original.Length || !Matches(config, original))
                    throw new InvalidOperationException("Files changed after scanning.");
            }
            File.Move(temp, destination, overwrite: false);
        }
        finally { File.Delete(temp); }
    }

    internal static bool Matches(Stream input, ReadOnlySpan<byte> original)
    {
        Span<byte> buffer = stackalloc byte[8192];
        while (!original.IsEmpty)
        {
            var read = input.Read(buffer);
            if (read == 0 || read > original.Length || !buffer[..read].SequenceEqual(original[..read])) return false;
            original = original[read..];
        }
        return input.ReadByte() == -1;
    }
}
