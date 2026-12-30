using Evermore.ConfigManager.Infrastructure;
using Microsoft.Win32;

namespace Evermore.ConfigManager;

internal static class SteamLocations
{
    internal static readonly ModsDiscovery Discovery = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Evermore"));

    private static readonly string[] MachineKeys =
        [@"HKEY_LOCAL_MACHINE\SOFTWARE\", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\"];

    private static string? Read(string key, string name)
    {
        try { return Registry.GetValue(key, name, null) as string; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    private static IEnumerable<string?> Roots()
    {
        yield return Read(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath");
        foreach (var prefix in MachineKeys) yield return Read(prefix + @"Valve\Steam", "InstallPath");
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            yield return Path.Combine(Environment.GetFolderPath(folder), "Steam");
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType != DriveType.Fixed) continue;
            foreach (var suffix in new[] { "Steam", "SteamLibrary", @"Games\Steam", @"Games\SteamLibrary",
                @"Program Files (x86)\Steam", @"Program Files\Steam" })
                yield return Path.Combine(drive.Name, suffix);
        }
    }

    internal static ModsLocation Resolve() => Discovery.Resolve(MachineKeys.Select(prefix =>
        Read(prefix + @"Microsoft\Windows\CurrentVersion\Uninstall\Steam App 413150", "InstallLocation")), Roots());
}
