using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed class ZipAuditCommand(ISnapshotSource source)
{
    public int Run(string[] args, TextWriter error)
    {
        if (args.Length != 4 || args[0] != "--audit")
        {
            error.WriteLine("Usage: --audit before.zip after.zip report.md");
            return 2;
        }
        try
        {
            var rows = Audit.Compare(source.Read(args[1]), source.Read(args[2]));
            var report = Audit.Markdown(rows);
            using var writer = new StreamWriter(new FileStream(args[3], FileMode.CreateNew, FileAccess.Write));
            writer.Write(report);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            error.WriteLine("Audit failed. Check both ZIPs and choose an unused report path.");
            return 1;
        }
    }
}
