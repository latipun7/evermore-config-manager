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
        values = new(strings, StringComparer.OrdinalIgnoreCase);
        if (keys.Count + values.Count > 500 || keys.Concat(values).Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 512))
            throw new InvalidDataException("Use at most 500 rules and 512 characters per rule.");
    }

    internal string? Match(JProperty property)
    {
        bool Matches(JToken token) => token is JArray array ? array.Any(Matches) :
            token.Type == JTokenType.String && values.Any(rule =>
                token.Value<string>()!.Contains(rule, StringComparison.OrdinalIgnoreCase));
        var key = keys.Contains(property.Name);
        var value = values.Count > 0 && Matches(property.Value);
        return (key, value) switch
        {
            (true, true) => "Custom private key + Custom private value",
            (true, false) => "Custom private key",
            (false, true) => "Custom private value",
            _ => null
        };
    }

    internal void Remove(JObject document)
    {
        if (keys.Count + values.Count == 0) return;
        foreach (var property in document.Descendants().OfType<JProperty>().Where(p => Match(p) != null).ToArray())
            property.Remove();
    }
}
