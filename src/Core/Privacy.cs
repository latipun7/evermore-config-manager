using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Evermore.ConfigManager.Core;

public enum ConfigStatus { Invalid, Duplicate, Sensitive, Review, Reviewed, Ready }
public enum Decision { Pending, Include, Exclude }
public sealed record Finding(string Path, string Reason, bool Sensitive, string Fingerprint, Decision Decision,
    bool Custom = false)
{
    public bool RequiresConfirmation => Sensitive || Custom;
}

public sealed class ModConfig
{
    public string Path { get; }
    public string Name { get; }
    public string? Id { get; }
    public ConfigStatus Status { get; private set; }
    public ImmutableArray<Finding> Findings { get; private set; } = [];
    public bool Eligible => Status is ConfigStatus.Ready or ConfigStatus.Reviewed;
    public string Display => $"{Status} · {Name} · {Path}";
    private readonly byte[]? original;
    private readonly byte[] manifestHash;
    private readonly JObject? sanitized;
    internal ExportExclusions Exclusions { get; }

    public ModConfig(string root, string path, byte[] manifest, byte[] bytes,
        IReadOnlyDictionary<string, Decision> rules, ExportExclusions? exclusions = null)
    {
        Exclusions = exclusions ?? ExportExclusions.Empty;
        Path = path;
        manifestHash = SHA256.HashData(manifest);
        var metadata = Snapshot.Parse(manifest);
        var id = metadata?.GetValue("UniqueID", StringComparison.OrdinalIgnoreCase);
        var name = metadata?.GetValue("Name", StringComparison.OrdinalIgnoreCase);
        Name = name?.Type == JTokenType.String ? name.ToString() : path.Split('/')[^2];
        if (id?.Type != JTokenType.String || string.IsNullOrWhiteSpace(id.ToString()) ||
            id.ToString().StartsWith("SMAPI.", StringComparison.OrdinalIgnoreCase)) return;
        Id = id.ToString();
        sanitized = Snapshot.Parse(bytes);
        if (sanitized is null) return;
        original = bytes.ToArray();
        Findings = Privacy.Review(sanitized, $"{root}|{Id}|{path}", rules, custom: Exclusions);
        Status = Findings.Any(f => f.Sensitive && f.Decision == Decision.Pending) ? ConfigStatus.Sensitive :
            Findings.Any(f => f.Decision == Decision.Pending) ? ConfigStatus.Review :
            Findings.IsEmpty ? ConfigStatus.Ready : ConfigStatus.Reviewed;
    }

    public byte[] OriginalBytes() => original?.ToArray() ?? throw new InvalidOperationException("Invalid config.");

    public bool MatchesManifest(Stream stream) => SHA256.HashData(stream).AsSpan().SequenceEqual(manifestHash);

    public byte[] BundleBytes() => Eligible && sanitized != null
        ? Encoding.UTF8.GetBytes(sanitized.ToString(Formatting.Indented))
        : throw new InvalidOperationException("Configuration is blocked from export.");

    public static void BlockDuplicates(IEnumerable<ModConfig> items)
    {
        foreach (var group in items.Where(i => i.Id != null).GroupBy(i => i.Id, StringComparer.Ordinal))
            if (group.Count() > 1)
                foreach (var item in group.Where(i => i.Status != ConfigStatus.Invalid))
                    item.Status = ConfigStatus.Duplicate;
    }
}

internal static class Privacy
{
    private const string Sensitive = "Credential or webhook";

    private static string? Reason(string name, string value)
    {
        var key = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", "");
        if (key == "startoken" && Regex.IsMatch(value, @"(?i)^(true|false)$")) return null;
        if (Regex.IsMatch(key, "(token|password|secret|apikey|accesskey|webhook(url)?|privatekey|authorization)$") ||
            Regex.IsMatch(value, @"(?i)/webhooks?/|[?&](token|key|signature|api_key|access_token)=|^Bearer\s"))
            return Sensitive;
        if (Regex.IsMatch(key, "^(email|username|steamid|playerid|ip|ipaddress|address)$") ||
            Regex.IsMatch(value, @"\S+@\S+\.\S+", RegexOptions.NonBacktracking))
            return "Personal identifier";
        if (Regex.IsMatch(value, @"(?i)(?:^|\s)[a-z]:[\\/]|^\\\\|/(users|home)/")) return "Local path";
        if (Regex.IsMatch(value, @"(?i)https?://") && !Regex.IsMatch(value,
            @"(?i)^https://(discord\.gg/[a-z0-9_-]+|discord\.com/invite/[a-z0-9_-]+|((www\.)?nexusmods\.com|github\.com)(/[a-z0-9_./-]*)?)/?$"))
            return "Unrecognized URL";
        return null;
    }

    public static ImmutableArray<Finding> Review(JObject document, string context,
        IReadOnlyDictionary<string, Decision> rules, bool mask = false, ExportExclusions? custom = null)
    {
        var findings = ImmutableArray.CreateBuilder<Finding>();
        var excluded = new List<JProperty>();
        foreach (var property in document.Descendants().OfType<JProperty>())
        {
            var value = property.Value;
            var matchRule = custom?.Match(property);
            var skipBuiltIn = value.Type is JTokenType.Null or JTokenType.Boolean ||
                value is JValue && string.IsNullOrWhiteSpace(value.ToString());
            var reason = skipBuiltIn ? null : Reason(property.Name, value is JValue ? value.ToString() : "");
            if (reason == null && value is JArray array)
            {
                foreach (var element in array.Children<JValue>())
                {
                    var match = Reason("", element.ToString());
                    reason ??= match;
                    if (match == Sensitive) { reason = Sensitive; break; }
                }
            }
            var sensitive = reason == Sensitive;
            if (matchRule != null) reason = reason == null ? matchRule : $"{matchRule} · {reason}";
            if (reason == null) continue;
            // Preserve legacy built-in fingerprints without inheriting approval for a new custom match.
            var scope = matchRule == null ? context : $"{context}|{matchRule}";
            var payload = JsonConvert.SerializeObject(new[] { scope, property.Path, value.ToString(Formatting.None) });
            var key = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
            var decision = rules.GetValueOrDefault(key);
            if (decision is not (Decision.Include or Decision.Exclude)) decision = Decision.Pending;
            findings.Add(new(property.Path, reason, sensitive, key, decision, matchRule != null));
            if (mask || decision == Decision.Exclude) excluded.Add(property);
        }
        foreach (var property in excluded)
            if (mask) property.Value = "[private]";
            else property.Remove();
        return findings.ToImmutable();
    }
}
