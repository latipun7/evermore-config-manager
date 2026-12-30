using System.Text.Json;
using Newtonsoft.Json;

namespace Evermore.ConfigManager.Core;

public static class JsonEditorText
{
    // Standalone JSON files are not HTML. Keep printable characters readable.
    internal static string Quote(string value) => JsonConvert.ToString(value, '"', StringEscapeHandling.Default);

    // RichEdit uses CR. Other Unicode separators can be data inside JSON strings.
    private static string NormalizeLines(string text, string ending) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", ending);

    public static string ForDisplay(string source) => NormalizeLines(Format(source), "\r");

    public static string ForSave(string text) => NormalizeLines(text, Environment.NewLine);

    private static string Format(string source)
    {
        if (source.Length > 500_000) return source;
        try
        {
            using var doc = JsonDocument.Parse(source);
            using var output = new StringWriter();
            using var writer = new JsonTextWriter(output) { Formatting = Formatting.Indented };
            Write(writer, doc.RootElement);
            writer.Flush();
            return output.ToString();
        }
        catch (System.Text.Json.JsonException) { return source; }
        catch (InvalidOperationException) { return source; } // Keep undecodable string escapes intact.
    }

    private static void Write(JsonTextWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in value.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    Write(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in value.EnumerateArray()) Write(writer, item);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteValue(value.GetString());
                break;
            default:
                // Keep numbers as typed, including exponents and high precision decimals.
                writer.WriteRawValue(value.GetRawText());
                break;
        }
    }
}
