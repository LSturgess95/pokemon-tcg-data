namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>A full set/expansion, as returned by fetching one set by id.</summary>
public sealed record Set
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public CardCount? CardCount { get; init; }

    public IReadOnlyList<CardBrief>? Cards { get; init; }

    public Legal? Legal { get; init; }

    public string? Logo { get; init; }

    public DateOnly? ReleaseDate { get; init; }

    public SerieReference? Serie { get; init; }

    public string? Symbol { get; init; }
}
