using System.Text.RegularExpressions;

namespace Evermore.ConfigManager.Infrastructure;

public sealed record ModsLocation(string? Detected, string? Saved)
{
    public string? Active => Saved ?? Detected;
}

public sealed class ModsDiscovery(string settingsRoot)
{
    private string Preference => Path.Combine(settingsRoot, "v2", "mods-folder.txt");
    private static bool Local(string? path) => !string.IsNullOrWhiteSpace(path) &&
        Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") && !path.StartsWith("//") &&
        path.IndexOfAny(Path.GetInvalidPathChars()) < 0;

    private static string[] Values(string path, string key)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 4_194_304) return [];
            var pattern = new Regex("^\\s*\"" + key + "\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
            return File.ReadLines(path).Select(line => pattern.Match(line)).Where(m => m.Success)
                .Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static string? Game(string? path)
    {
        if (!Local(path) || !File.Exists(Path.Combine(path!, "Stardew Valley.exe"))) return null;
        var mods = Path.Combine(path!, "Mods");
        return Directory.Exists(mods) ? Path.GetFullPath(mods) : null;
    }

    public static string? Detect(IEnumerable<string?> installs, IEnumerable<string?> roots)
    {
        foreach (var install in installs)
            if (Game(install) is { } direct) return direct;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.OfType<string>().Where(Local))
        {
            var libraries = new[] { root }
                .Concat(Values(Path.Combine(root, "steamapps", "libraryfolders.vdf"), "path"))
                .Concat(Values(Path.Combine(root, "config", "libraryfolders.vdf"), "path"));
            foreach (var library in libraries.Where(Local))
            {
                if (!seen.Add(library)) continue;
                var apps = Path.Combine(library, "steamapps");
                var name = Values(Path.Combine(apps, "appmanifest_413150.acf"), "installdir")
                    .FirstOrDefault() ?? "Stardew Valley";
                if (name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                if (Game(Path.Combine(apps, "common", name)) is { } mods) return mods;
            }
        }
        return null;
    }

    public ModsLocation Resolve(IEnumerable<string?> installs, IEnumerable<string?> roots)
    {
        var detected = Detect(installs, roots);
        var preference = File.Exists(Preference) ? Preference : Path.Combine(settingsRoot, "mods-folder.txt");
        try
        {
            if (File.Exists(preference) && new FileInfo(preference).Length <= 65536)
            {
                var saved = File.ReadAllText(preference).Trim();
                if (Local(saved) && Directory.Exists(saved)) return new(detected, Path.GetFullPath(saved));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new(detected, null);
    }

    public void Save(string? path)
    {
        if (path != null && (!Local(path) || !Directory.Exists(path)))
            throw new ArgumentException("Choose an existing local directory.");
        Directory.CreateDirectory(Path.GetDirectoryName(Preference)!);
        // An empty v2 preference explicitly overrides a legacy saved folder.
        File.WriteAllText(Preference, path is null ? "" : Path.GetFullPath(path));
    }
}
