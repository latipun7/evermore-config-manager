using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Evermore.ConfigManager.Core;

public sealed record SettingChange(string Key, string Before, string After);
public sealed record ModChange(string Path, string Name, string Id, bool IsNew, IReadOnlyList<SettingChange> Settings)
{
    public string Status => IsNew ? "New" : Settings.Count == 0 ? "Unchanged" : "Changed";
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
                Privacy.Review(before, "", empty, mask: true);
                Privacy.Review(after, "", empty, mask: true);
                Diff(before, after, "", changes);
            }
            result.Add(new(item.Path, item.Name, item.Id!, !found, changes));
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
    {
        var paths = selected.Where(i => i.Eligible).Select(i => i.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var included = rows.Where(row => paths.Contains(row.Path) && (row.IsNew || row.Settings.Count > 0))
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var text = new StringBuilder("# Evermore configuration changes").AppendLine().AppendLine()
            .AppendLine($"**Before** {Audit.Cell(Path.GetFileName(baseline))}  ").AppendLine("**After** Active mods")
            .AppendLine().AppendLine($"{included.Length} mods, {included.Sum(r => r.Settings.Count)} changed settings, {included.Count(r => r.IsNew)} new configs.")
            .AppendLine("Only checked configs are included. Masked values may hide changes.");
        foreach (var row in included)
        {
            text.AppendLine().AppendLine($"## {Audit.Cell(row.Name)}").AppendLine().AppendLine(Audit.Cell(row.Id));
            if (row.IsNew) { text.AppendLine().AppendLine("New config"); continue; }
            text.AppendLine().AppendLine("| Key | Before | After |").AppendLine("| --- | --- | --- |");
            foreach (var change in row.Settings)
                text.AppendLine($"| {Audit.Cell(change.Key)} | {Audit.Cell(change.Before)} | {Audit.Cell(change.After)} |");
        }
        return text.ToString();
    }
}
