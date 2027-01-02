using System.Text.RegularExpressions;

namespace Evermore.ConfigManager.Core;

public sealed record OutputName(string Prefix, string Extension)
{
    public static readonly OutputName Bundle = new("Evermore-Configs", ".zip");
    public static readonly OutputName Backup = new("Evermore-Private", ".zip");
    public static readonly OutputName Changelog = new("Evermore-changes", ".md");

    public string? Resolve(string input, DateTime time)
    {
        var name = input.Trim();
        if (name.Length == 0) return $"{Prefix}-{time:yyyyMMdd-HHmmssfff}{Extension}";
        if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            name = name[..^Extension.Length].TrimEnd();
        if (name.Length == 0 || name.Length + Extension.Length > 255 || name.EndsWith('.') ||
            Regex.IsMatch(name, """[<>:"/\\|?*\x00-\x1f]""") ||
            Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³]) *(?:\.|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return null;
        return name + Extension;
    }
}
