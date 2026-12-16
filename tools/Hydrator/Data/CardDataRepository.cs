using System.Text;
using System.Text.Json.Nodes;

namespace Hydrator.Data;

/// <summary>One set's card file, e.g. cards/en/sv4pt5.json.</summary>
public sealed class CardFile(string setId, string path, JsonArray cards, string originalText)
{
    public string SetId { get; } = setId;
    public JsonArray Cards { get; } = cards;

    /// <summary>Writes the file if anything changed. Returns true if it was written.</summary>
    public bool Save()
    {
        var text = JsonDataWriter.Serialize(Cards, trailingNewline: originalText.EndsWith('\n'));
        if (text == originalText) return false;
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return true;
    }
}

/// <summary>Reads the sets list and card files of the data repo.</summary>
public sealed class CardDataRepository
{
    private readonly string _root;
    private readonly string _language;

    public CardDataRepository(string root, string language = "en")
    {
        _root = root;
        _language = language;
        if (!File.Exists(SetsPath)) throw new FileNotFoundException($"No sets file at {SetsPath}.");
    }

    private string SetsPath => Path.Combine(_root, "sets", $"{_language}.json");

    /// <summary>Every set in sets/&lt;lang&gt;.json.</summary>
    public IReadOnlyList<JsonObject> LoadSets() => ((JsonArray)Parse(File.ReadAllText(SetsPath))).OfType<JsonObject>().ToList();

    public CardFile LoadCards(string setId)
    {
        var path = Path.Combine(_root, "cards", _language, $"{setId}.json");
        // Normalise CRLF (from a Windows checkout) so an unchanged file compares equal on save.
        var text = File.ReadAllText(path).Replace("\r\n", "\n");
        return new CardFile(setId, path, (JsonArray)Parse(text), text);
    }

    /// <summary>Finds the data repo (the folder with sets/ and cards/) from the current directory upwards.</summary>
    public static string FindRoot()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "sets")) && Directory.Exists(Path.Combine(dir.FullName, "cards")))
                return dir.FullName;
        }
        throw new DirectoryNotFoundException("Run this from inside the data repo (the folder containing sets/ and cards/).");
    }

    private static JsonNode Parse(string text) => JsonNode.Parse(text) ?? throw new InvalidDataException("Empty JSON file.");
}
