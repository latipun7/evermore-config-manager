using Newtonsoft.Json.Linq;

namespace Evermore.ConfigManager.Core;

public sealed class ExportExclusions
{
    private readonly HashSet<string> keys;
    private readonly HashSet<string> values;
    public static ExportExclusions Empty { get; } = new([], []);

    public ExportExclusions(IEnumerable<string> names, IEnumerable<string> strings)
    {
        keys = new(names, StringComparer.OrdinalIgnoreCase);
        values = new(strings, StringComparer.Ordinal);
        if (keys.Count + values.Count > 500 || keys.Concat(values).Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 512))
            throw new InvalidDataException("Use at most 500 rules and 512 characters per rule.");
    }

    internal IReadOnlyList<string> Remove(JObject document)
    {
        if (keys.Count + values.Count == 0) return [];
        bool Matches(JToken value) => value.Type == JTokenType.String && values.Contains(value.Value<string>()!);
        var removed = new List<string>();
        foreach (var property in document.Descendants().OfType<JProperty>().ToArray())
        {
            if (!keys.Contains(property.Name) && !Matches(property.Value) &&
                !(property.Value is JArray array && array.Descendants().Any(t =>
                    t.Parent is JArray && Matches(t)))) continue;
            removed.Add(property.Path);
            property.Remove();
        }
        return removed;
    }
}
