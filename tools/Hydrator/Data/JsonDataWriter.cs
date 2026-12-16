using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hydrator.Data;

/// <summary>
/// Writes JSON in the same style as the existing data files, so a changed field shows up as a
/// changed line in git rather than a rewritten file: 2-space indent, LF line endings, UTF-8 without
/// a BOM, property order and number text kept as they were, and characters like é and × left as-is.
/// </summary>
public static class JsonDataWriter
{
    private static readonly JsonWriterOptions Options = new()
    {
        Indented = true,
        IndentCharacter = ' ',
        IndentSize = 2,
        NewLine = "\n",
        Encoder = MinimalEscapingEncoder.Instance,
    };

    public static string Serialize(JsonNode node, bool trailingNewline)
    {
        var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, Options))
        {
            node.WriteTo(writer);
        }

        var text = Encoding.UTF8.GetString(buffer.ToArray());
        return trailingNewline ? text + "\n" : text;
    }

    /// <summary>
    /// Escapes only what JSON requires (quote, backslash, control characters). The built-in encoders
    /// escape all non-ASCII (Default) or some of it (UnsafeRelaxedJsonEscaping escapes U+FEFF, which
    /// appears in the data), either of which would rewrite text that didn't change.
    /// </summary>
    private sealed class MinimalEscapingEncoder : JavaScriptEncoder
    {
        public static readonly MinimalEscapingEncoder Instance = new();

        public override int MaxOutputCharactersPerInputCharacter => 6;

        public override bool WillEncode(int unicodeScalar) =>
            unicodeScalar < 0x20 || unicodeScalar == '"' || unicodeScalar == '\\';

        public override unsafe int FindFirstCharacterToEncode(char* text, int textLength)
        {
            for (var i = 0; i < textLength; i++)
            {
                if (WillEncode(text[i])) return i;
            }
            return -1;
        }

        public override unsafe bool TryEncodeUnicodeScalar(int unicodeScalar, char* buffer, int bufferLength, out int numberOfCharactersWritten)
        {
            var escaped = unicodeScalar switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\b' => "\\b",
                '\f' => "\\f",
                _ when WillEncode(unicodeScalar) => $"\\u{unicodeScalar:x4}",
                _ => char.ConvertFromUtf32(unicodeScalar),
            };

            numberOfCharactersWritten = 0;
            if (escaped.Length > bufferLength) return false;
            for (var i = 0; i < escaped.Length; i++) buffer[i] = escaped[i];
            numberOfCharactersWritten = escaped.Length;
            return true;
        }
    }
}
