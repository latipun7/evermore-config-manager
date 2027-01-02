using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class ZipAuditCommand(ISnapshotSource source)
{
    public const string ArchiveUsage = "--audit before.zip after.zip report.md";
    public const string LiveUsage = "--audit current.zip Mods report.md [previous.zip]";

    public int Run(string[] args, TextWriter error)
    {
        if (args.Length is not (4 or 5) || args[0] != "--audit" ||
            (args.Length == 5 && !Directory.Exists(args[2])))
        {
            error.WriteLine($"Usage: {ArchiveUsage}");
            error.WriteLine($"       {LiveUsage}");
            return 2;
        }
        try
        {
            var live = Directory.Exists(args[2]);
            var current = source.Read(args[1]);
            var rows = live
                ? Audit.Verify(current, new ModsSnapshotSource().Read(args[2]),
                    args.Length == 5 ? source.Read(args[4]) : null)
                : Audit.Compare(current, source.Read(args[2]));
            var report = Audit.Markdown(rows, live);
            using var writer = new StreamWriter(new FileStream(args[3], FileMode.CreateNew, FileAccess.Write));
            writer.Write(report);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            error.WriteLine("Audit failed. Check input paths and choose an unused report path.");
            return 1;
        }
    }
}
