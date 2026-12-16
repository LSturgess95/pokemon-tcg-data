using Hydrator.Data;

namespace Hydrator.Hydrators;

/// <summary>
/// One API that adds data to the card JSON. To add another API, implement this and add it to the
/// list in Program.cs.
/// </summary>
public interface IHydrator
{
    /// <summary>Name used on the command line, e.g. "tcgdex".</summary>
    string Name { get; }

    /// <summary>
    /// Hydrates the given sets (all sets when <paramref name="onlySetIds"/> is empty): matches each
    /// card in the JSON to the API's data, writes the selected fields onto it, and saves the file.
    /// </summary>
    Task<HydrationReport> HydrateAsync(CardDataRepository data, IReadOnlyCollection<string> onlySetIds, CancellationToken cancellationToken);
}

public sealed class HydrationReport
{
    public int SetsMatched { get; set; }
    public int CardsMatched { get; set; }
    public int FilesChanged { get; set; }

    /// <summary>Sets in the JSON the API has no match for.</summary>
    public List<string> UnmatchedSets { get; } = [];

    /// <summary>Cards in the JSON the API has no match for, as card ids.</summary>
    public List<string> UnmatchedCards { get; } = [];

    /// <summary>Cards that matched but whose API data couldn't be fetched, with the reason.</summary>
    public List<string> Failures { get; } = [];
}
