using System.ComponentModel;

namespace Evermore.ConfigManager.Core;

public sealed class MainViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string? FilePath { get; private set; }
    public string FileName => Path.GetFileName(FilePath) ?? "No file selected";

    public void SelectFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (FilePath == path) return;

        FilePath = path;
        PropertyChanged?.Invoke(this, new(nameof(FilePath)));
        PropertyChanged?.Invoke(this, new(nameof(FileName)));
    }
}
