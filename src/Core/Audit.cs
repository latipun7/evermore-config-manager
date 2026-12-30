using System.Collections.Immutable;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Evermore.ConfigManager.Core;

public interface ISnapshotSource
{
    Snapshot Read(string path, CancellationToken cancellationToken = default);
}

public sealed class Snapshot
{
    private readonly Dictionary<string, JObject?> documents = new(StringComparer.OrdinalIgnoreCase);
    internal IReadOnlyDictionary<string, JObject?> Documents => documents;

    public void Add(string path, byte[] bytes)
    {
        if (!documents.TryAdd(path, null))
            throw new InvalidDataException("Duplicate configuration path.");

        documents[path] = Parse(bytes);
    }

    public static bool IsValid(byte[] bytes) => Parse(bytes) != null;

    internal static JObject? Parse(byte[] bytes)
    {
        using var stream = new StreamReader(new MemoryStream(bytes), detectEncodingFromByteOrderMarks: true);
        using var reader = new JsonTextReader(stream) { DateParseHandling = DateParseHandling.None };
        try
        {
            var document = JObject.Load(reader, new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
            while (reader.Read())
                if (reader.TokenType != JsonToken.Comment) return null;
            return document;
        }
        catch (JsonException)
        {
            // Keep the invalid path without exposing parser messages or values.
            return null;
        }
    }
}

public enum AuditStatus { Invalid, Added, Removed, Identical, Modified, Missing, Unmanaged, LegacyCandidate }

public sealed record AuditRow(string Path, AuditStatus Status, ImmutableArray<string> Pointers);

public static class Audit
{
    public static ImmutableArray<AuditRow> Compare(Snapshot before, Snapshot after,
        CancellationToken cancellationToken = default) => CompareInputs(before, after, false, null, cancellationToken);

    public static ImmutableArray<AuditRow> Verify(Snapshot current, Snapshot active, Snapshot? previous = null,
        CancellationToken cancellationToken = default) => CompareInputs(current, active, true, previous, cancellationToken);

    private static ImmutableArray<AuditRow> CompareInputs(Snapshot before, Snapshot after, bool live,
        Snapshot? previous, CancellationToken cancellationToken)
    {
        var a = before.Documents;
        var b = after.Documents;
        var comparer = StringComparer.OrdinalIgnoreCase;
        var rows = ImmutableArray.CreateBuilder<AuditRow>();
        foreach (var path in a.Keys.Union(b.Keys, comparer).Order(comparer))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hasBefore = a.TryGetValue(path, out var left);
            var hasAfter = b.TryGetValue(path, out var right);
            var changes = ImmutableArray.CreateBuilder<string>();
            AuditStatus status;
            if ((hasBefore && left is null) || (hasAfter && right is null)) status = AuditStatus.Invalid;
            else if (!hasBefore)
            {
                status = !live ? AuditStatus.Added :
                    previous?.Documents.GetValueOrDefault(path) is not null
                        ? AuditStatus.LegacyCandidate : AuditStatus.Unmanaged;
            }
            else if (!hasAfter) status = live ? AuditStatus.Missing : AuditStatus.Removed;
            else
            {
                Diff(left, right, "", changes, cancellationToken);
                status = changes.Count == 0 ? AuditStatus.Identical : AuditStatus.Modified;
            }
            rows.Add(new(path, status, changes.ToImmutable()));
        }
        return rows.ToImmutable();
    }

    private static void Diff(JToken? left, JToken? right, string path,
        ImmutableArray<string>.Builder changes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (left is JObject a && right is JObject b)
        {
            var keys = a.Properties().Concat(b.Properties()).Select(p => p.Name);
            foreach (var key in keys.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                var segment = key.Replace("~", "~0").Replace("/", "~1");
                Diff(a[key], b[key], path + "/" + segment, changes, token);
            }
        }
        else if (!JToken.DeepEquals(left, right)) changes.Add(path);
    }

    private static string Label(AuditStatus status) =>
        status == AuditStatus.LegacyCandidate ? "Legacy candidate" : status.ToString();

    public static string Markdown(ImmutableArray<AuditRow> rows, bool live = false)
    {
        var text = new StringBuilder("# Evermore configuration audit").AppendLine().AppendLine();
        if (live)
            text.AppendLine("Active Mods compared with the current ZIP. Missing paths may be optional.")
                .AppendLine("A legacy candidate may have been regenerated. Never delete it based on this status alone.")
                .AppendLine();
        foreach (var group in rows.GroupBy(row => row.Status).OrderBy(group => group.Key))
            text.AppendLine($"- {Label(group.Key)}: {group.Count()}");
        text.AppendLine().AppendLine("| Status | Path | Changed keys |").AppendLine("| --- | --- | --- |");
        foreach (var row in rows)
            text.AppendLine($"| {Label(row.Status)} | {Cell(row.Path)} | {string.Join("<br>", row.Pointers.Select(Cell))} |");
        return text.ToString();
    }

    internal static string Cell(string value)
    {
        // The diff values are already JSON. Protect only Markdown structure here.
        var text = new StringBuilder(value.Length);
        int run = 0, longest = 0;
        foreach (char ch in value)
        {
            run = ch == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
            switch (ch)
            {
                case '|': text.Append(@"\|"); break;
                case '\r': text.Append(@"\r"); break;
                case '\n': text.Append(@"\n"); break;
                case '\t': text.Append(@"\t"); break;
                default:
                    if (char.IsControl(ch) || ch is '\u2028' or '\u2029')
                        text.Append(@"\u").Append(((int)ch).ToString("x4"));
                    else text.Append(ch);
                    break;
            }
        }
        // A longer delimiter keeps literal backticks inside the code span.
        var fence = new string('`', longest + 1);
        var pad = value.StartsWith('`') || value.EndsWith('`') ||
            (value.StartsWith(' ') && value.EndsWith(' ') && value.Trim().Length > 0) ? " " : "";
        return $"{fence}{pad}{text}{pad}{fence}";
    }
}
