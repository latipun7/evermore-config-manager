using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Evermore.ConfigManager;

public sealed partial class MainWindow
{
    private static readonly Regex JsonTokens = new(
        """(?<comment>//[^\r\n]*|/\*[\s\S]*?\*/)|(?<quoted>"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*')|(?<literal>true|false|null)\b|(?<number>-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)|(?<key>[\w$]+)""",
        RegexOptions.NonBacktracking);

    private static string ReadJson(RichEditBox box)
    {
        box.Document.GetText(TextGetOptions.None, out var text);
        // RichEdit appends a paragraph terminator and uses CR for internal line breaks.
        return text.EndsWith('\r') ? text[..^1] : text;
    }

    private static string FormatJson(string source)
    {
        if (source.Length > 500_000) return source;
        try
        {
            using var doc = JsonDocument.Parse(source);
            return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
        }
        catch (JsonException) { return source; } // Preserve comments and relaxed mod syntax.
    }

    private RichEditBox JsonView(string source, bool preview)
    {
        var box = new RichEditBox
        {
            FontFamily = new FontFamily("Cascadia Mono"), FontSize = 14,
            IsSpellCheckEnabled = false, IsTextPredictionEnabled = false,
            AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap,
            MinHeight = 180, MaxHeight = 400, Padding = new Thickness(12)
        };
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        box.Document.SetText(TextSetOptions.None, FormatJson(source).ReplaceLineEndings("\r"));
        string? painted = null;
        void Paint()
        {
            var text = ReadJson(box);
            if (text == painted || text.Length > 150_000) return;
            painted = text;
            var dark = Root.ActualTheme == ElementTheme.Dark;
            Color Ink(uint rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            var doc = box.Document;
            doc.BatchDisplayUpdates();
            try
            {
                doc.GetRange(0, text.Length).CharacterFormat.ForegroundColor = Ink(dark ? 0xF6F5F0u : 0x191E27u);
                foreach (Match match in JsonTokens.Matches(text))
                {
                    bool key = text.AsSpan(match.Index + match.Length).TrimStart().StartsWith(":");
                    var rgb = match.Groups["comment"].Success ? (dark ? 0xA7B0C3u : 0x505968u)
                        : key ? (dark ? 0xFF9CB0u : 0xAC1940u)
                        : match.Groups["number"].Success ? (dark ? 0xFFCA80u : 0x854506u)
                        : match.Groups["literal"].Success ? (dark ? 0x93C5FFu : 0x174FADu)
                        : dark ? 0x8FDDB7u : 0x126348u;
                    doc.GetRange(match.Index, match.Index + match.Length).CharacterFormat.ForegroundColor = Ink(rgb);
                }
            }
            finally { doc.ApplyDisplayUpdates(); }
        }
        Paint();
        box.IsReadOnly = preview;
        if (!preview)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            timer.Tick += (_, _) => { timer.Stop(); Paint(); };
            box.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
            box.Unloaded += (_, _) => timer.Stop();
        }
        return box;
    }
}
