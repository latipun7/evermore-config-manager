using System.Text.Json;
using Evermore.ConfigManager.Core;

namespace Evermore.ConfigManager.Infrastructure;

public sealed record ExportRules(string[] Keys, string[] Values)
{
    public ExportExclusions Compile() => new(Keys, Values);

    public static ExportRules Load(string path)
    {
        if (!File.Exists(path)) return new([], []);
        try
        {
            var rules = JsonSerializer.Deserialize<ExportRules>(File.ReadAllBytes(path));
            if (rules is not { Keys: not null, Values: not null }) throw new InvalidDataException();
            rules.Compile();
            return rules;
        }
        catch (JsonException ex) { throw new InvalidDataException("Invalid export rules.", ex); }
    }

    public void Save(string path)
    {
        Compile();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this));
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
