using System.Text;
using System.Text.Json;

namespace Evermore.ConfigManager.Core;

public sealed class SettingsDraft
{
    public sealed class Field(string label, JsonTokenType type, string original, int start, int end)
    {
        private readonly string baseline = original;
        public string Label => label;
        public JsonTokenType Type => type;
        public string Value { get; set; } = original;
        public bool Changed => Value != baseline;
        internal int Start => start;
        internal int End => end;
        public void Reset() => Value = baseline;

        public bool Valid => type switch
        {
            JsonTokenType.Number => IsNumber(Value),
            JsonTokenType.True or JsonTokenType.False => Value is "true" or "false",
            _ => true
        };

        private static bool IsNumber(string value)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(value);
                var reader = new Utf8JsonReader(bytes);
                return reader.Read() && reader.TokenType == JsonTokenType.Number &&
                    reader.ValueSpan.Length == bytes.Length;
            }
            catch (JsonException) { return false; }
        }
    }

    private readonly byte[] source;
    private readonly List<Field> fields = [];
    public IReadOnlyList<Field> Fields => fields;

    public SettingsDraft(string json)
    {
        source = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(source, new JsonReaderOptions
        {
            AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip
        });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new JsonException();
        ReadValue(ref reader, "");
        if (reader.Read()) throw new JsonException();
    }

    private void ReadValue(ref Utf8JsonReader reader, string label)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var key = reader.GetString();
                    reader.Read();
                    ReadValue(ref reader, label.Length == 0 ? key! : $"{label} › {key}");
                }
                break;
            case JsonTokenType.StartArray:
                int index = 0;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    ReadValue(ref reader, $"{label}[{index++}]");
                break;
            case JsonTokenType.Null:
                break;
            default:
                if (fields.Count >= 250) throw new NotSupportedException();
                var value = reader.TokenType == JsonTokenType.String
                    ? reader.GetString()! : Encoding.UTF8.GetString(reader.ValueSpan);
                fields.Add(new(label, reader.TokenType, value, (int)reader.TokenStartIndex, (int)reader.BytesConsumed));
                break;
        }
    }

    // Replace only edited tokens so comments, formatting and untouched numbers survive.
    public string Render()
    {
        using var result = new MemoryStream();
        int cursor = 0;
        foreach (var field in fields.Where(f => f.Changed))
        {
            if (!field.Valid) throw new InvalidDataException("Invalid setting value.");
            result.Write(source, cursor, field.Start - cursor);
            result.Write(field.Type == JsonTokenType.String
                ? JsonSerializer.SerializeToUtf8Bytes(field.Value) : Encoding.UTF8.GetBytes(field.Value));
            cursor = field.End;
        }
        result.Write(source, cursor, source.Length - cursor);
        return Encoding.UTF8.GetString(result.ToArray());
    }
}
