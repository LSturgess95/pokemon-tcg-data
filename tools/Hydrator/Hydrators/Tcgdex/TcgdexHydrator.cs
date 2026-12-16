using System.Text.Json.Nodes;
using Hydrator.Clients.Tcgdex;
using Hydrator.Clients.Tcgdex.Contracts;
using Hydrator.Clients.Tcgdex.Exceptions;
using Hydrator.Data;

namespace Hydrator.Hydrators.Tcgdex;

/// <summary>
/// Adds TCGdex data to each card:
/// <list type="bullet">
/// <item><c>tcgdexId</c>: the card's id in TCGdex, e.g. "sv04.5-001".</item>
/// <item><c>variants</c>: which print variants exist (normal, holo, reverse, firstEdition, wPromo).</item>
/// </list>
/// To write more fields, add them in <see cref="Apply"/>.
/// </summary>
public sealed class TcgdexHydrator(ITcgdexClient client) : IHydrator
{
    /// <summary>Cards fetched at once. TCGdex is free and shared, so keep this modest.</summary>
    private const int Concurrency = 8;

    public string Name => "tcgdex";

    public async Task<HydrationReport> HydrateAsync(CardDataRepository data, IReadOnlyCollection<string> onlySetIds, CancellationToken cancellationToken)
    {
        var report = new HydrationReport();
        var tcgdexSets = await client.SearchSetsAsync(cancellationToken: cancellationToken);

        var ourSets = data.LoadSets()
            .Select(s => (string)s["id"]!)
            .Where(id => onlySetIds.Count == 0 || onlySetIds.Contains(id))
            .ToList();

        foreach (var setId in ourSets)
        {
            var tcgdexSetIds = TcgdexMatching.FindSetIds(setId, tcgdexSets);
            if (tcgdexSetIds.Count == 0)
            {
                report.UnmatchedSets.Add(setId);
                Console.WriteLine($"{setId}: no matching TCGdex set");
                continue;
            }

            var tcgdexCards = new List<CardBrief>();
            foreach (var id in tcgdexSetIds)
            {
                var set = await WithRetry(() => client.GetSetAsync(id, cancellationToken: cancellationToken), cancellationToken);
                tcgdexCards.AddRange(set.Cards ?? []);
            }

            var file = data.LoadCards(setId);
            var cards = file.Cards.OfType<JsonObject>().ToList();
            var matches = TcgdexMatching.MatchCards(
                cards.Select(c => ((string)c["id"]!, (string)c["number"]!, (string)c["name"]!)).ToList(),
                tcgdexCards);

            await Parallel.ForEachAsync(
                cards.Where(c => matches.ContainsKey((string)c["id"]!)),
                new ParallelOptions { MaxDegreeOfParallelism = Concurrency, CancellationToken = cancellationToken },
                async (card, ct) =>
                {
                    var tcgdexId = matches[(string)card["id"]!].Id;
                    try
                    {
                        var full = await WithRetry(() => client.GetCardAsync(tcgdexId, cancellationToken: ct), ct);
                        lock (card.Root) Apply(card, full);
                    }
                    catch (TcgdexException ex)
                    {
                        lock (report) report.Failures.Add($"{card["id"]} ({tcgdexId}): {ex.Message}");
                    }
                });

            foreach (var card in cards.Where(c => !matches.ContainsKey((string)c["id"]!)))
            {
                // These fields come only from TCGdex, so a card that no longer matches loses them.
                card.Remove("tcgdexId");
                card.Remove("variants");
                report.UnmatchedCards.Add((string)card["id"]!);
            }
            report.SetsMatched++;
            report.CardsMatched += matches.Count;

            var saved = file.Save();
            if (saved) report.FilesChanged++;
            Console.WriteLine($"{setId} → {string.Join(" + ", tcgdexSetIds)}: {matches.Count}/{cards.Count} cards matched" +
                              (saved ? ", file updated" : ", no changes"));
        }

        return report;
    }

    /// <summary>Writes the selected TCGdex fields onto one card. Existing values are overwritten in place.</summary>
    private static void Apply(JsonObject card, Card tcgdex)
    {
        card["tcgdexId"] = tcgdex.Id;

        if (tcgdex.Variants is { } v)
        {
            var variants = new JsonObject();
            if (v.FirstEdition is { } firstEdition) variants["firstEdition"] = firstEdition;
            if (v.Holo is { } holo) variants["holo"] = holo;
            if (v.Normal is { } normal) variants["normal"] = normal;
            if (v.Reverse is { } reverse) variants["reverse"] = reverse;
            if (v.WPromo is { } wPromo) variants["wPromo"] = wPromo;
            card["variants"] = variants;
        }
    }

    /// <summary>Retries rate limits and transient failures (5xx, network) with a short backoff. Not-found is not retried.</summary>
    private static async Task<T> WithRetry<T>(Func<Task<T>> call, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await call();
            }
            catch (TcgdexException ex) when (ex is not TcgdexNotFoundException && attempt < 4)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt * attempt), cancellationToken);
            }
        }
    }
}
