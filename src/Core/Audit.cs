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

        using var stream = new StreamReader(new MemoryStream(bytes), detectEncodingFromByteOrderMarks: true);
        using var reader = new JsonTextReader(stream) { DateParseHandling = DateParseHandling.None };
        try
        {
            var document = JObject.Load(reader, new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
            while (reader.Read())
                if (reader.TokenType != JsonToken.Comment) return;
            documents[path] = document;
        }
        catch (JsonException)
        {
            // Keep the invalid path without exposing parser messages or values.
        }
    }
}

public enum AuditStatus { Invalid, Added, Removed, Identical, Modified }

public sealed record AuditRow(string Path, AuditStatus Status, ImmutableArray<string> Pointers);

public static class Audit
{
    public static ImmutableArray<AuditRow> Compare(Snapshot before, Snapshot after,
        CancellationToken cancellationToken = default)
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
            else if (!hasBefore) status = AuditStatus.Added;
            else if (!hasAfter) status = AuditStatus.Removed;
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

    public static string Markdown(ImmutableArray<AuditRow> rows)
    {
        var text = new StringBuilder("# Evermore configuration audit").AppendLine().AppendLine();
        foreach (var group in rows.GroupBy(row => row.Status).OrderBy(group => group.Key))
            text.AppendLine($"- {group.Key}: {group.Count()}");
        text.AppendLine().AppendLine("| Status | Path | Changed keys |").AppendLine("| --- | --- | --- |");
        foreach (var row in rows)
            text.AppendLine($"| {row.Status} | {Cell(row.Path)} | {string.Join("<br>", row.Pointers.Select(Cell))} |");
        return text.ToString();
    }

    private static string Cell(string value)
    {
        var escaped = JsonConvert.ToString(value, '"', StringEscapeHandling.EscapeHtml);
        return "`" + escaped[1..^1].Replace("`", "\\u0060").Replace("|", "\\u007c") + "`";
    }
}
