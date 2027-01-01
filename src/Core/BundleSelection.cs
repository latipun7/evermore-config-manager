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
    private bool showComparison;
    public string StatusLabel => showComparison && Comparison != null ? Comparison : Config?.Status.ToString() ?? Comparison ?? "";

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

public sealed class BundleSelection
{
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

    public void Update(string? folder, IReadOnlyList<ModConfig> items)
    {
        var previous = Selected.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!string.Equals(root, folder, StringComparison.OrdinalIgnoreCase)) previous.Clear();
        root = folder;
        Rows = SortRows(items.Select(item => new BundleRow(item) { Selected = previous.Contains(item.Path) }));
    }

    public BundleRow[] Filter(string query, IReadOnlyCollection<string>? statuses = null) => Rows
        .Where(row => statuses is not { Count: > 0 } || (row.Comparison != null && statuses.Contains(row.Comparison)))
        .Where(row =>
        row.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Config?.Id?.Contains(query, StringComparison.OrdinalIgnoreCase) == true).ToArray();

    public void SelectVisible(string query, bool selected, IReadOnlyCollection<string>? statuses = null)
    {
        foreach (var row in Filter(query, statuses)) row.Selected = selected;
    }
}
