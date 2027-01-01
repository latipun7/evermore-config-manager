using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;

namespace Evermore.ConfigManager.Core;

public sealed class BundleReview
{
    private readonly ModConfig source;
    private readonly List<(SettingChange Display, string[] Keys, JToken? Previous, bool Editable)> changes = [];
    private readonly HashSet<int> overrides = [];
    public bool Approved { get; private set; }
    public string Status { get; }
    public bool Pending => Status != "Unchanged" && !Approved;
    public int Count => changes.Count;
    public SettingChange this[int index] => changes[index].Display;
    public bool Editable(int index) => changes[index].Editable;
    public bool Applied(int index) => overrides.Contains(index);

    public BundleReview(ModConfig item, Snapshot snapshot)
    {
        source = item;
        var found = snapshot.Documents.TryGetValue(item.Path, out var original);
        var before = (JObject?)original?.DeepClone() ?? new JObject();
        var after = Snapshot.Parse(item.BundleBytes())!;
        var equal = JToken.DeepEquals(before, after);
        Status = !found ? "New" : original == null ? "Invalid ZIP config" : equal ? "Unchanged" : "Changed";
        if (equal || found && original == null) return;

        var rules = new Dictionary<string, Decision>();
        var masked = Privacy.Review(before, "", rules, true, item.Exclusions)
            .Concat(Privacy.Review(after, "", rules, true, item.Exclusions))
            .Select(f => f.Path).ToHashSet();
        Visit(before, after, []);

        void Visit(JToken? left, JToken? right, string[] keys)
        {
            if (JToken.DeepEquals(left, right)) return;
            if (left is JObject a && right is JObject b)
            {
                foreach (var key in a.Properties().Concat(b.Properties()).Select(p => p.Name).Distinct().Order(StringComparer.Ordinal))
                    Visit(a[key], b[key], [.. keys, key]);
                return;
            }
            var path = (right ?? left!).Path;
            bool editable = !masked.Contains(path) && right is JValue && (left == null ||
                left.Type == right.Type && left.Type != JTokenType.Null);
            changes.Add((new(path, left?.ToString(Formatting.None) ?? "(absent)",
                right?.ToString(Formatting.None) ?? "(absent)"), keys, left, editable));
        }
    }

    internal BundleReview Refresh(ModConfig item, Snapshot baseline)
    {
        var next = new BundleReview(item, baseline);
        if (source.Id == item.Id && source.OriginalBytes().AsSpan().SequenceEqual(item.OriginalBytes()) &&
            source.BundleBytes().AsSpan().SequenceEqual(item.BundleBytes()) && Status == next.Status &&
            changes.Select(c => (c.Display, c.Editable)).SequenceEqual(next.changes.Select(c => (c.Display, c.Editable))))
        {
            next.overrides.UnionWith(overrides);
            next.Approved = Approved;
        }
        return next;
    }

    public void Toggle(int index)
    {
        if (!Editable(index)) throw new InvalidOperationException("Unavailable setting.");
        if (!overrides.Add(index)) overrides.Remove(index);
        Approved = false;
    }

    public void UsePrevious()
    {
        for (int i = 0; i < Count; i++)
            if (Editable(i) && changes[i].Previous != null) overrides.Add(i);
        Approved = false;
    }

    public void Reset() { overrides.Clear(); Approved = false; }
    public void Approve() => Approved = true;

    public byte[] Render(ModConfig item, bool requireReview)
    {
        if (item != source || requireReview && Pending) throw new InvalidOperationException("Review required.");
        var bytes = item.BundleBytes();
        if (overrides.Count == 0) return bytes;
        var result = Snapshot.Parse(bytes)!;
        foreach (int index in overrides)
        {
            var (_, keys, value, _) = changes[index];
            var parent = result;
            foreach (var key in keys.SkipLast(1)) parent = (JObject)parent[key]!;
            if (value == null) parent.Remove(keys[^1]);
            else parent[keys[^1]] = value.DeepClone();
        }
        return Encoding.UTF8.GetBytes(result.ToString(Formatting.Indented));
    }
}
