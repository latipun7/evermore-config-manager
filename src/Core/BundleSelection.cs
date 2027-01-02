using System.ComponentModel;

namespace Evermore.ConfigManager.Core;

public sealed class BundleRow : INotifyPropertyChanged
{
    public BundleRow(ModConfig config)
    {
        Config = config;
        Path = config.Path;
        Name = config.Name;
        Eligible = config.Eligible;
    }

    public BundleRow(ModChange change)
    {
        Path = change.Path;
        Name = change.Name;
        Comparison = change.Status;
        Eligible = true;
        SetDisplay(true, true);
    }

    public ModConfig? Config { get; }
    public string Path { get; }
    public string Name { get; }
    public bool Eligible { get; }
    public string? Comparison { get; set; }
    public bool ShowSelection { get; private set; }
    public BundleReview? Review { get; set; }
    public string ExportStatus => !Eligible ? "Blocked" : Review?.Approved == true ? "Reviewed" : Review?.Status ?? "";
    private bool showComparison;
    public string StatusLabel => showComparison && Comparison != null ? Comparison :
        ShowSelection && !showComparison && Review != null ? ExportStatus : Config?.Status.ToString() ?? Comparison ?? "";

    public void SetDisplay(bool multiSelect, bool compare)
    {
        ShowSelection = multiSelect;
        showComparison = compare;
        PropertyChanged?.Invoke(this, new(nameof(ShowSelection)));
        PropertyChanged?.Invoke(this, new(nameof(StatusLabel)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool selected;
    public bool Selected
    {
        get => selected;
        set
        {
            if (value == selected || (value && !Eligible)) return;
            selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }
}

public sealed class PreviousBundle
{
    private readonly HashSet<string> paths;
    public Snapshot Snapshot { get; }
    public string Name { get; }

    public PreviousBundle(Snapshot snapshot, IReadOnlyList<BundleRow> rows, string name)
    {
        Name = Path.GetFileName(name);
        Snapshot = snapshot;
        paths = snapshot.Documents.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matched = rows.Where(Contains).ToArray();
        Missing = paths.Except(matched.Select(row => row.Path), StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        Blocked = matched.Where(row => !row.Eligible)
            .Select(row => (row.Path, row.Config!.Status)).ToArray();
        EligibleCount = matched.Length - Blocked.Length;
        OutsideCount = rows.Count - matched.Length;
    }

    public string[] Missing { get; }
    public (string Path, ConfigStatus Status)[] Blocked { get; }
    public int EligibleCount { get; }
    public int OutsideCount { get; }
    public bool Contains(BundleRow row) => paths.Contains(row.Path);
}

public sealed class BundleSelection
{
    public void ApplyPrevious(PreviousBundle reference, bool replace)
    {
        foreach (var row in Rows)
        {
            row.Review = row.Eligible ? new BundleReview(row.Config!, reference.Snapshot) : null;
            row.SetDisplay(true, false);
            if (reference.Contains(row)) row.Selected = true;
            else if (replace) row.Selected = false;
        }
    }
    private string? root;
    public IReadOnlyList<BundleRow> Rows { get; private set; } = [];
    public IEnumerable<ModConfig> Selected => Rows.Where(row => row.Selected).Select(row => row.Config).OfType<ModConfig>();
    public IEnumerable<string> SelectedPaths => Rows.Where(row => row.Selected).Select(row => row.Path);

    public void LoadComparison(IEnumerable<ModChange> changes) =>
        Rows = SortRows(changes.Select(change => new BundleRow(change)));

    private static BundleRow[] SortRows(IEnumerable<BundleRow> rows) => rows
        .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
        .ThenBy(row => row.Path, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public void Update(string? folder, IReadOnlyList<ModConfig> items, Snapshot? baseline = null)
    {
        var previous = Selected.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!string.Equals(root, folder, StringComparison.OrdinalIgnoreCase)) previous.Clear();
        var reviews = Rows.Where(r => r.Review != null && root == folder)
            .ToDictionary(r => r.Path, r => r.Review!);
        root = folder;
        Rows = SortRows(items.Select(item => new BundleRow(item) { Selected = previous.Contains(item.Path) }));
        if (baseline != null)
            foreach (var row in Rows.Where(r => r.Eligible))
                row.Review = reviews.TryGetValue(row.Path, out var old)
                    ? old.Refresh(row.Config!, baseline) : new BundleReview(row.Config!, baseline);
    }

    public BundleRow[] Filter(string query, IReadOnlyCollection<string>? statuses = null,
        Func<BundleRow, bool>? membership = null) => Rows
        .Where(row => membership == null || membership(row))
        .Where(row => statuses is not { Count: > 0 } || (row.Comparison != null && statuses.Contains(row.Comparison)))
        .Where(row =>
        row.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Config?.Id?.Contains(query, StringComparison.OrdinalIgnoreCase) == true).ToArray();

    public void SelectVisible(string query, bool selected, IReadOnlyCollection<string>? statuses = null,
        Func<BundleRow, bool>? membership = null)
    {
        foreach (var row in Filter(query, statuses, membership)) row.Selected = selected;
    }
}
