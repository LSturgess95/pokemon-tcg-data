using Hydrator.Clients.Tcgdex;
using Hydrator.Data;
using Hydrator.Hydrators;
using Hydrator.Hydrators.Tcgdex;
using Microsoft.Extensions.Logging;

// Usage: dotnet run --project tools/Hydrator -- <api> [setId ...]
//   e.g. dotnet run --project tools/Hydrator -- tcgdex           (every set)
//        dotnet run --project tools/Hydrator -- tcgdex sv4pt5 me1 (just these sets)

using var loggerFactory = LoggerFactory.Create(b => b.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));

// Add new API implementations here.
IHydrator[] hydrators =
[
    new TcgdexHydrator(TcgdexClientFactory.Create(loggerFactory.CreateLogger<TcgdexClient>())),
];

var hydrator = hydrators.FirstOrDefault(h => h.Name == args.FirstOrDefault());
if (hydrator is null)
{
    Console.Error.WriteLine($"Usage: dotnet run --project tools/Hydrator -- <api> [setId ...]\nAPIs: {string.Join(", ", hydrators.Select(h => h.Name))}");
    return 2;
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };

var data = new CardDataRepository(CardDataRepository.FindRoot());
var report = await hydrator.HydrateAsync(data, args.Skip(1).ToHashSet(StringComparer.Ordinal), cancel.Token);

Console.WriteLine();
Console.WriteLine($"{hydrator.Name}: {report.SetsMatched} sets matched, {report.CardsMatched} cards hydrated, {report.FilesChanged} files changed.");
if (report.UnmatchedSets.Count > 0) Console.WriteLine($"Sets with no match ({report.UnmatchedSets.Count}): {string.Join(", ", report.UnmatchedSets)}");
if (report.UnmatchedCards.Count > 0) Console.WriteLine($"Cards with no match ({report.UnmatchedCards.Count}): {string.Join(", ", report.UnmatchedCards)}");
foreach (var failure in report.Failures) Console.WriteLine($"Failed: {failure}");

return report.Failures.Count > 0 ? 1 : 0;
