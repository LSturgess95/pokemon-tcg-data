// Crawls scrydex.com card pages for every set in sets/v1/en and writes
// cards/v1/en/{setId}.json, without prices, marketplaces or pop_reports.
//
// Usage (from the repo root):
//   dotnet run --project tools/FullDataCrawler -c Release -- [--delay 1.5] [setId ...]
//
// - One request at a time, at least --delay seconds apart (default 1.5).
// - Only fetches what's missing: a set is complete when its file has as many cards
//   as the "total" in sets/v1/en/{setId}.json. Cards already saved are kept as
//   they are. Delete a file to fetch that set again.
// - A set's file is written only once all its missing cards are fetched, so an
//   interrupted run carries on where it stopped.
// - Backs off on "too many requests" and server errors, and stops the whole run
//   if Scrydex keeps refusing or blocks the requests.
// - Progress goes to the console and to tools/FullDataCrawler/crawl.log.

using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hydrator.Data;
using Shared;

var delay = TimeSpan.FromSeconds(1.5);
var onlySets = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--delay" && i + 1 < args.Length && double.TryParse(args[++i], out var seconds) && seconds >= 0.2)
        delay = TimeSpan.FromSeconds(seconds);
    else if (args[i].StartsWith('-'))
    {
        Console.Error.WriteLine("Usage: dotnet run --project tools/FullDataCrawler -c Release -- [--delay seconds (min 0.2)] [setId ...]");
        return 2;
    }
    else onlySets.Add(args[i]);
}

var root = FindRoot();
var outDir = Path.Combine(root, "cards", "v1", "en");
Directory.CreateDirectory(outDir);
using var log = new StreamWriter(Path.Combine(root, "tools", "FullDataCrawler", "crawl.log"), append: true) { AutoFlush = true };
void Log(string message)
{
    var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
    Console.WriteLine(line);
    log.WriteLine(line);
}

// Cards Scrydex lists but has no working page for: Unown "?" in ex10.
var unreachableCards = new Dictionary<string, int> { ["ex10"] = 1 };

// Scrydex's own card total for each set, less any it has no page for.
var totals = Directory.GetFiles(Path.Combine(root, "sets", "v1", "en"), "*.json")
    .Select(f => JsonNode.Parse(File.ReadAllText(f))!)
    .ToDictionary(s => s["id"]!.GetValue<string>(), s => s["total"]!.GetValue<int>());
foreach (var (id, count) in unreachableCards)
    if (totals.ContainsKey(id)) totals[id] -= count;

var unknown = onlySets.Except(totals.Keys).ToList();
if (unknown.Count > 0) { Console.Error.WriteLine($"Not in sets/v1/en: {string.Join(", ", unknown)}"); return 2; }
var sets = totals.Keys.Where(id => onlySets.Count == 0 || onlySets.Contains(id)).Order(StringComparer.Ordinal).ToList();

List<JsonNode> LoadSaved(string setId)
{
    var path = Path.Combine(outDir, setId + ".json");
    if (!File.Exists(path)) return [];
    var array = JsonNode.Parse(File.ReadAllText(path))!.AsArray();
    var cards = array.Select(c => c!).ToList();
    array.Clear(); // detach the cards so they can go into a new array
    return cards;
}
var missing = sets.ToDictionary(id => id, id => totals[id] - LoadSaved(id).Count);
var todo = sets.Where(id => missing[id] > 0).ToList();
var estimatedRequests = todo.Sum(id => missing[id] + totals[id] / 250 + 2) + 1;
Log($"Starting: {sets.Count} sets, {sets.Count - todo.Count} already complete, {todo.Count} to fetch " +
    $"({todo.Sum(id => missing[id]):N0} cards, ~{estimatedRequests:N0} requests, {delay.TotalSeconds:0.##}s apart, about {TimeSpan.FromSeconds(estimatedRequests * delay.TotalSeconds):h\\h\\ mm\\m}).");
if (todo.Count == 0) return 0;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); Log("Ctrl+C: stopping after the current request."); };

var http = new ThrottledClient(delay, Log);
var client = new ScrydexClient(http, Log);
var saved = new List<string>();
var incomplete = new List<string>();
var timer = Stopwatch.StartNew();
try
{
    // The expansions index links to every set page.
    var index = await http.GetStringAsync("https://scrydex.com/pokemon/expansions", cts.Token)
        ?? throw new StopCrawlException("the expansions index returned 404");
    var setLinks = Regex.Matches(index, "href=\"(/pokemon/expansions/[^\"?#]+)[^\"]*\"")
        .Select(m => m.Groups[1].Value).Distinct()
        .ToDictionary(l => l[(l.LastIndexOf('/') + 1)..], l => l);

    foreach (var (setId, n) in todo.Select((id, i) => (id, i + 1)))
    {
        var setTimer = Stopwatch.StartNew();
        if (!setLinks.TryGetValue(setId, out var setLink))
        {
            Log($"[{n}/{todo.Count}] {setId}: not on Scrydex's expansions page, skipped.");
            incomplete.Add(setId);
            continue;
        }

        // Set pages show at most 250 cards: read on until a page adds nothing new.
        var cardLinks = new List<string>();
        for (var page = 1; ; page++)
        {
            var setPage = await http.GetStringAsync($"https://scrydex.com{setLink}" + (page > 1 ? $"?page={page}" : ""), cts.Token);
            var newLinks = setPage is null ? [] : Regex.Matches(setPage, "href=\"(/pokemon/cards/[^\"?#]+)[^\"]*\"")
                .Select(m => m.Groups[1].Value)
                .Where(l => l[(l.LastIndexOf('/') + 1)..].StartsWith(setId + "-", StringComparison.Ordinal))
                .Distinct().Except(cardLinks).ToList();
            if (newLinks.Count == 0) break;
            cardLinks.AddRange(newLinks);
        }

        // A card whose number is "?" (Unown ? in ex10) is linked as ".../ex10-??variant=...", so its
        // link ends at the dash. Scrydex has no working page for it under any spelling: leave it out.
        var unreachable = cardLinks.Where(l => l.EndsWith('-')).ToList();
        if (unreachable.Count > 0)
        {
            cardLinks = cardLinks.Except(unreachable).ToList();
            Log($"  {setId}: leaving out {unreachable.Count} card(s) whose number is '?'; Scrydex has no working page for them.");
        }

        if (cardLinks.Count == 0)
        {
            Log($"[{n}/{todo.Count}] {setId}: no cards found on its set page, skipped.");
            incomplete.Add(setId);
            continue;
        }

        var cards = LoadSaved(setId);
        var savedIds = cards.Select(c => c["id"]!.GetValue<string>()).ToHashSet();
        var added = 0;
        var failed = new List<string>();
        foreach (var link in cardLinks)
        {
            var cardId = Uri.UnescapeDataString(link[(link.LastIndexOf('/') + 1)..]);
            if (savedIds.Contains(cardId)) continue;
            var card = await client.GetCardAsync("https://scrydex.com" + link, cardId, cts.Token);
            if (card is null) failed.Add(cardId); else { cards.Add(card); added++; }
        }

        var counts = $"{added} cards added, now {cards.Count} of {totals[setId]}, {setTimer.Elapsed:mm\\:ss}";
        if (failed.Count > 0)
        {
            Log($"[{n}/{todo.Count}] {setId}: INCOMPLETE, not saved; will retry next run. {counts}. Failed: {string.Join(", ", failed)}");
            incomplete.Add(setId);
            continue;
        }

        var array = new JsonArray(cards.OrderBy(c => NumberKey(c).Number).ThenBy(c => NumberKey(c).Text, StringComparer.Ordinal).ToArray());
        var path = Path.Combine(outDir, setId + ".json");
        File.WriteAllText(path + ".tmp", JsonDataWriter.Serialize(array, trailingNewline: true));
        File.Move(path + ".tmp", path, overwrite: true);
        if (cards.Count == totals[setId]) saved.Add(setId); else incomplete.Add(setId);
        Log($"[{n}/{todo.Count}] {setId}: {(cards.Count == totals[setId] ? "complete" : "SAVED, BUT COUNT DOESN'T MATCH THE TOTAL")}, {counts}.");
    }
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
    Log("Stopped by Ctrl+C.");
}
catch (StopCrawlException e)
{
    Log($"STOPPED: {e.Message}");
}

Log($"Finished in {timer.Elapsed:h\\h\\ mm\\m}: {saved.Count} sets completed, {http.Requests:N0} requests. " +
    (incomplete.Count > 0 ? $"Not complete: {string.Join(", ", incomplete)}." : ""));
return incomplete.Count > 0 || cts.IsCancellationRequested ? 1 : 0;

static (int Number, string Text) NumberKey(JsonNode card)
{
    var text = card["number"]?.GetValue<string>() ?? "";
    var digits = Regex.Match(text, @"^\d+");
    return (digits.Success ? int.Parse(digits.Value) : int.MaxValue, text);
}

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (Directory.Exists(Path.Combine(dir.FullName, "sets")) && Directory.Exists(Path.Combine(dir.FullName, "cards")))
            return dir.FullName;
    throw new InvalidOperationException("Run this from inside the pokemon-tcg-data repo.");
}

sealed class ScrydexClient(ThrottledClient http, Action<string> log)
{
    static readonly string[] Removed = ["prices", "marketplaces", "pop_reports"];
    const int MaxConsecutiveCardFailures = 5;

    int consecutiveCardFailures;

    /// <summary>Fetches a card page and returns its API data without prices, marketplaces or pop_reports; null if unavailable.</summary>
    public async Task<JsonNode?> GetCardAsync(string url, string cardId, CancellationToken ct)
    {
        var page = await http.GetStringAsync(url, ct);
        JsonNode? card = null;
        string problem = "page not found (404)";
        if (page is not null)
        {
            var match = Regex.Match(page, "data-terminal-trigger-json-value=\"([^\"]*)\"");
            problem = "no API data on the page";
            if (match.Success)
            {
                var response = JsonNode.Parse(WebUtility.HtmlDecode(match.Groups[1].Value))?.AsObject();
                card = response?["data"];
                response?.Remove("data"); // detach so it can go into the set's array
                problem = $"API data is for {card?["id"]} instead";
                if (card?["id"]?.GetValue<string>() != cardId) card = null;
            }
        }

        if (card is null)
        {
            log($"  {cardId}: {problem}.");
            if (++consecutiveCardFailures >= MaxConsecutiveCardFailures)
                throw new StopCrawlException($"{MaxConsecutiveCardFailures} cards in a row failed; the page layout may have changed or requests are being challenged.");
            return null;
        }

        consecutiveCardFailures = 0;
        Strip(card);
        return card;
    }

    static void Strip(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in Removed) obj.Remove(key);
            foreach (var (_, value) in obj) Strip(value);
        }
        else if (node is JsonArray array)
            foreach (var item in array) Strip(item);
    }
}
