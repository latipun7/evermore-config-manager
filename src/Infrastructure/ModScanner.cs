using System.Text.Json;
using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public static class ModScanner
{
    public static IReadOnlyList<ModConfig> Scan(string root, IReadOnlyDictionary<string, Decision> rules,
        CancellationToken token = default, ExportExclusions? exclusions = null)
    {
        var items = new List<ModConfig>();
        long total = 0;
        byte[] Read(string path)
        {
            using var stream = File.OpenRead(path);
            var length = stream.Length;
            if (length > 16_000_000 || (total += length) > 128_000_000)
                throw new InvalidDataException("Scan size limit exceeded.");
            var data = new byte[(int)length];
            stream.ReadExactly(data);
            if (stream.ReadByte() != -1) throw new IOException("File changed during scan.");
            return data;
        }

        foreach (var file in ModsSnapshotSource.ConfigFiles(root, token))
        {
            if (items.Count >= 10_000) throw new InvalidDataException("Too many configurations.");
            var path = Path.GetRelativePath(root, file).Replace('\\', '/');
            try
            {
                var manifest = Read(Path.Combine(Path.GetDirectoryName(file)!, "manifest.json"));
                items.Add(new(root, path, manifest, Read(file), rules, exclusions));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                items.Add(new(root, path, [], [], rules));
            }
        }
        ModConfig.BlockDuplicates(items);
        return items.OrderBy(i => i.Path, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}

public sealed class ReviewStore(string settingsRoot)
{
    private readonly Dictionary<string, Decision> session = new();
    public bool IsSessionOnly(string key) => session.ContainsKey(key);
    public void Reset(string key)
    {
        var saved = Load();
        if (saved.Remove(key)) Save(saved);
        session.Remove(key);
    }

    public void ResetAll()
    {
        // Keep an empty v2 file so legacy decisions cannot reappear.
        Save(new());
        session.Clear();
    }
    private string FilePath => Path.Combine(settingsRoot, "v2", "rules.json");

    private Dictionary<string, Decision> Load()
    {
        var path = File.Exists(FilePath) ? FilePath : Path.Combine(settingsRoot, "rules.json");
        var result = new Dictionary<string, Decision>();
        if (!File.Exists(path)) return result;
        try
        {
            var stored = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(path));
            if (stored == null) throw new InvalidDataException("Invalid privacy rules.");
            foreach (var (key, value) in stored)
                if (value is "Include" or "Exclude")
                    result[key] = value == "Include" ? Decision.Include : Decision.Exclude;
            return result;
        }
        catch (JsonException)
        {
            throw new InvalidDataException("Invalid privacy rules.");
        }
    }

    public IReadOnlyDictionary<string, Decision> Current()
    {
        var result = Load();
        foreach (var pair in session) result[pair.Key] = pair.Value;
        return result;
    }

    public void Apply(ModConfig item, IReadOnlyDictionary<string, Decision> edits, bool remember,
        bool confirmedSensitive = false)
    {
        var findings = item.Findings.ToDictionary(f => f.Fingerprint);
        if (item.Status is ConfigStatus.Duplicate or ConfigStatus.Invalid || edits.Count == 0 ||
            edits.Any(edit => !findings.TryGetValue(edit.Key, out var finding) ||
                edit.Value is not (Decision.Include or Decision.Exclude) ||
                (finding.RequiresConfirmation && edit.Value == Decision.Include && !confirmedSensitive)))
            throw new InvalidOperationException("Review a valid finding and confirm private inclusions.");

        var saved = Load();
        var changed = false;
        foreach (var (key, value) in edits)
        {
            if (remember) { saved[key] = value; changed = true; }
            else changed |= saved.Remove(key);
        }
        if (changed) Save(saved);
        foreach (var pair in edits)
        {
            if (remember) session.Remove(pair.Key);
            else session[pair.Key] = pair.Value;
        }
    }

    private void Save(Dictionary<string, Decision> saved)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(
                saved.ToDictionary(pair => pair.Key, pair => pair.Value.ToString())));
            File.Move(temp, FilePath, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
