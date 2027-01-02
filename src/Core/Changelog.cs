using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Evermore.ConfigManager.Core;

public sealed record SettingChange(string Key, string Before, string After);
public sealed record ModChange(string Path, string Name, string Id, bool IsNew, IReadOnlyList<SettingChange> Settings)
{
    public bool IsRemoved { get; init; }
    public string Status => IsRemoved ? "Removed" : IsNew ? "New" : Settings.Count == 0 ? "Unchanged" : "Changed";
}

public static class Changelog
{
    public static IReadOnlyList<ModChange> Compare(IEnumerable<ModConfig> scan, Snapshot baseline)
    {
        var result = new List<ModChange>();
        foreach (var item in scan.Where(i => i.Eligible))
        {
            var changes = new List<SettingChange>();
            var found = baseline.Documents.TryGetValue(item.Path, out var original);
            if (found)
            {
                if (original is null) throw new InvalidDataException("Invalid matching configuration.");
                var before = (JObject)original.DeepClone();
                var after = Snapshot.Parse(item.BundleBytes())!;
                var empty = new Dictionary<string, Decision>();
                item.Exclusions.Remove(before);
                item.Exclusions.Remove(after);
                Privacy.Review(before, "", empty, mask: true);
                Privacy.Review(after, "", empty, mask: true);
                Diff(before, after, "", changes);
            }
            result.Add(new(item.Path, item.Name, item.Id!, !found, changes));
        }
        return result;
    }

    public static IReadOnlyList<ModChange> CompareArchives(Snapshot previous, Snapshot current, ExportExclusions exclusions)
    {
        var result = new List<ModChange>();
        var empty = new Dictionary<string, Decision>();
        JObject? Read(Snapshot snapshot, string path)
        {
            if (!snapshot.Documents.TryGetValue(path, out var source)) return null;
            if (source == null) throw new InvalidDataException("Invalid config in archive.");
            var document = (JObject)source.DeepClone();
            exclusions.Remove(document);
            Privacy.Review(document, "", empty, mask: true);
            return document;
        }

        foreach (var path in previous.Documents.Keys.Union(current.Documents.Keys, StringComparer.OrdinalIgnoreCase)
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            var left = Read(previous, path);
            var right = Read(current, path);
            var changes = new List<SettingChange>();
            if (left != null && right != null) Diff(left, right, "", changes);
            var name = path.Split('/');
            result.Add(new ModChange(path, name.Length > 1 ? name[^2] : path, path, left == null, changes)
                { IsRemoved = right == null });
        }
        return result;
    }

    private static void Diff(JToken? left, JToken? right, string path, List<SettingChange> changes)
    {
        if (left is JObject a && right is JObject b)
        {
            foreach (var key in a.Properties().Concat(b.Properties()).Select(p => p.Name).Distinct().Order(StringComparer.Ordinal))
                Diff(a[key], b[key], path.Length == 0 ? key : $"{path}.{key}", changes);
        }
        else if (!JToken.DeepEquals(left, right))
            changes.Add(new(path, left?.ToString(Formatting.None) ?? "(absent)", right?.ToString(Formatting.None) ?? "(absent)"));
    }

    public static string Markdown(string baseline, IEnumerable<ModChange> rows, IEnumerable<ModConfig> selected)
        => Markdown(baseline, null, rows, selected.Where(i => i.Eligible).Select(i => i.Path));

    public static string Markdown(string baseline, string? current, IEnumerable<ModChange> rows, IEnumerable<string> selectedPaths,
        bool fullBundle = false)
    {
        var paths = selectedPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var included = rows.Where(row => paths.Contains(row.Path) && (row.IsNew || row.IsRemoved || row.Settings.Count > 0))
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var text = new StringBuilder("# Evermore configuration changes").AppendLine().AppendLine()
            .AppendLine($"**Before** {Audit.Cell(Path.GetFileName(baseline))}  ").AppendLine(current == null ? "**After** Active mods" : $"**After** {Audit.Cell(Path.GetFileName(current))}")
            .AppendLine().AppendLine($"{included.Length} mods, {included.Sum(r => r.Settings.Count)} changed settings, {included.Count(r => r.IsNew)} new configs, {included.Count(r => r.IsRemoved)} removed.")
            .AppendLine(fullBundle ? "Compared complete bundles. Masked values may hide changes."
                : "Only checked configs are included. Masked values may hide changes.");
        foreach (var row in included)
        {
            text.AppendLine().AppendLine($"## {Audit.Cell(row.Name)}").AppendLine().AppendLine(Audit.Cell(row.Id));
            if (row.IsRemoved) { text.AppendLine().AppendLine("Removed config"); continue; }
            if (row.IsNew) { text.AppendLine().AppendLine("New config"); continue; }
            text.AppendLine().AppendLine("| Key | Before | After |").AppendLine("| --- | --- | --- |");
            foreach (var change in row.Settings)
                text.AppendLine($"| {Audit.Cell(change.Key)} | {Audit.Cell(change.Before)} | {Audit.Cell(change.After)} |");
        }
        return text.ToString();
    }
}
