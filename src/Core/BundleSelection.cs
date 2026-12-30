using System.ComponentModel;

namespace Evermore.ConfigManager.Core;

public sealed class BundleRow(ModConfig config) : INotifyPropertyChanged
{
    public ModConfig Config { get; } = config;
    public string? Comparison { get; set; }
    public bool ShowSelection { get; private set; }
    private bool showComparison;
    public string StatusLabel => showComparison && Comparison != null ? Comparison : Config.Status.ToString();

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
            if (value == selected || (value && !Config.Eligible)) return;
            selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }
}

public sealed class BundleSelection
{
    private string? root;
    public IReadOnlyList<BundleRow> Rows { get; private set; } = [];
    public IEnumerable<ModConfig> Selected => Rows.Where(row => row.Selected).Select(row => row.Config);

    public void Update(string? folder, IReadOnlyList<ModConfig> items)
    {
        var previous = Selected.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!string.Equals(root, folder, StringComparison.OrdinalIgnoreCase)) previous.Clear();
        root = folder;
        Rows = items.Select(item => new BundleRow(item) { Selected = previous.Contains(item.Path) }).ToArray();
    }

    public BundleRow[] Filter(string query, string? status = null) => Rows
        .Where(row => status == null || row.Comparison == status)
        .Where(row =>
        row.Config.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Config.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Config.Id?.Contains(query, StringComparison.OrdinalIgnoreCase) == true).ToArray();

    public void SelectVisible(string query, bool selected, string? status = null)
    {
        foreach (var row in Filter(query, status)) row.Selected = selected;
    }
}
