using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Hydrator.Clients.Tcgdex.Contracts;

namespace Hydrator.Hydrators.Tcgdex;

/// <summary>How sets and cards in the JSON are paired with TCGdex's.</summary>
public static partial class TcgdexMatching
{
    /// <summary>
    /// Sets whose TCGdex id can't be worked out from ours. Most sets need no entry: the ids are
    /// either identical (base1) or differ only by zero-padding and ".5" (sv4pt5 → sv04.5), which
    /// <see cref="FindSetIds"/> handles. A set can map to more than one TCGdex set.
    /// </summary>
    private static readonly Dictionary<string, string[]> SetOverrides = new(StringComparer.Ordinal)
    {
        ["base6"] = ["lc"],
        ["bp"] = ["bog"],
        ["hsp"] = ["hgssp"],
        ["ex10"] = ["ex10", "exu"], // TCGdex keeps the Unown A–Z, !, ? cards in their own set
        ["sm35"] = ["sm3.5"],
        ["sm75"] = ["sm7.5"],
        ["swsh35"] = ["swsh3.5"],
        ["swsh45"] = ["swsh4.5"],
        ["swsh45sv"] = ["swsh4.5sv"],
        ["pgo"] = ["swsh10.5"],
        ["cel25c"] = ["cel25cc"],
        ["zsv10pt5"] = ["sv10.5b"],
        ["rsv10pt5"] = ["sv10.5w"],
        ["me55"] = ["30th"],
        ["me55c"] = ["30th-c"],
        ["tk1a"] = ["tk-ex-latia"],
        ["tk1b"] = ["tk-ex-latio"],
        ["tk2a"] = ["tk-ex-p"],
        ["tk2b"] = ["tk-ex-m"],
        ["fut20"] = ["fut2020"],
        ["mcd11"] = ["2011bw"],
        ["mcd12"] = ["2012bw"],
        ["mcd14"] = ["2014xy"],
        ["mcd15"] = ["2015xy"],
        ["mcd16"] = ["2016xy"],
        ["mcd17"] = ["2017sm"],
        ["mcd18"] = ["2018sm"],
        ["mcd19"] = ["2019sm"],
        ["mcd21"] = ["2021swsh"],
        ["mcd22"] = ["2022swsh"],
    };

    /// <summary>The TCGdex set ids for one of our sets, or an empty list if there's no match.</summary>
    public static IReadOnlyList<string> FindSetIds(string ourSetId, IReadOnlyCollection<SetReference> tcgdexSets)
    {
        if (SetOverrides.TryGetValue(ourSetId, out var overridden)) return overridden;
        if (tcgdexSets.Any(s => s.Id == ourSetId)) return [ourSetId];

        var normalized = tcgdexSets.Where(s => NormalizeSetId(s.Id) == ourSetId).Select(s => s.Id).ToList();
        return normalized.Count == 1 ? normalized : [];
    }

    /// <summary>
    /// Pairs our cards with TCGdex's.
    /// <list type="number">
    /// <item>By number within the set ("001" = "1", case-insensitive), as long as the names are
    /// compatible. The name check stops a coincidental number match, e.g. in a classic collection
    /// where we use each card's original number and TCGdex numbers them 001, 002…</item>
    /// <item>Otherwise by name: first exact, then compatible, and only when the match is unique
    /// in both directions.</item>
    /// </list>
    /// </summary>
    public static Dictionary<string, CardBrief> MatchCards(IReadOnlyList<(string Id, string Number, string Name)> ourCards, IReadOnlyList<CardBrief> tcgdexCards)
    {
        var byNumber = tcgdexCards.Where(c => c.LocalId is not null).ToLookup(c => NormalizeNumber(c.LocalId!));
        var matches = new Dictionary<string, CardBrief>(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);

        foreach (var card in ourCards)
        {
            var candidates = byNumber[NormalizeNumber(card.Number)].Where(c => NamesCompatible(c.Name, card.Name)).ToList();
            if (candidates.Count > 1) candidates = candidates.Where(c => NormalizeName(c.Name) == NormalizeName(card.Name)).ToList();
            if (candidates.Count == 1 && used.Add(candidates[0].Id)) matches[card.Id] = candidates[0];
        }

        MatchByName(ourCards, tcgdexCards, matches, used, (a, b) => NormalizeName(a) == NormalizeName(b));
        MatchByName(ourCards, tcgdexCards, matches, used, NamesCompatible);
        return matches;
    }

    /// <summary>Matches remaining cards whose names pair up uniquely in both directions.</summary>
    private static void MatchByName(
        IReadOnlyList<(string Id, string Number, string Name)> ourCards, IReadOnlyList<CardBrief> tcgdexCards,
        Dictionary<string, CardBrief> matches, HashSet<string> used, Func<string, string, bool> sameName)
    {
        var ourRemaining = ourCards.Where(c => !matches.ContainsKey(c.Id)).ToList();
        var theirRemaining = tcgdexCards.Where(c => !used.Contains(c.Id)).ToList();

        foreach (var card in ourRemaining)
        {
            var theirs = theirRemaining.Where(t => !used.Contains(t.Id) && sameName(t.Name, card.Name)).ToList();
            if (theirs.Count != 1) continue;
            if (ourRemaining.Count(o => !matches.ContainsKey(o.Id) && sameName(theirs[0].Name, o.Name)) != 1) continue;

            matches[card.Id] = theirs[0];
            used.Add(theirs[0].Id);
        }
    }

    /// <summary>
    /// Whether two names plausibly belong to the same card: equal once normalised, one contained in
    /// the other ("Basic Grass Energy" / "Grass Energy", "Palkia LV.X" / "Palkia"), or at most two
    /// characters apart ("Imposter" / "Impostor").
    /// </summary>
    private static bool NamesCompatible(string a, string b)
    {
        var x = NormalizeName(a);
        var y = NormalizeName(b);
        return x == y || x.Contains(y, StringComparison.Ordinal) || y.Contains(x, StringComparison.Ordinal) || EditDistance(x, y) <= 2;
    }

    private static int EditDistance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var substitution = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j] + 1, current[j - 1] + 1));
            }
            previous = current;
        }
        return previous[b.Length];
    }

    /// <summary>sv04.5 → sv4pt5, me01 → me1, swsh12.5gg → swsh12pt5gg.</summary>
    private static string NormalizeSetId(string tcgdexId) =>
        LeadingZeros().Replace(tcgdexId.ToLowerInvariant(), "").Replace(".5", "pt5", StringComparison.Ordinal);

    /// <summary>"001" → "1", "SM05" → "SM5", "tg01" → "TG1", "%3F" → "?" (TCGdex stores Unown ? URL-encoded).</summary>
    private static string NormalizeNumber(string number) =>
        LeadingZeros().Replace(Uri.UnescapeDataString(number.Trim()).ToUpperInvariant(), "");

    /// <summary>Letters and digits only, lowercase, accents removed: "Charizard-GX" = "Charizard GX", "Pokémon" = "pokemon".</summary>
    private static string NormalizeName(string name)
    {
        var builder = new StringBuilder();
        foreach (var ch in name.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(ch) && CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(ch));
        }
        return builder.ToString();
    }

    /// <summary>Zeros at the start of a run of digits, unless the run is just "0".</summary>
    [GeneratedRegex(@"(?<![0-9])0+(?=[0-9])")]
    private static partial Regex LeadingZeros();
}
