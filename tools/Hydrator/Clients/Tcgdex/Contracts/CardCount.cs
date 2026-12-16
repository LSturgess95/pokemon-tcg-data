namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>
/// A breakdown of how many cards a set has. Every field is optional because
/// TCGdex reuses this same shape in two places that populate different
/// subsets of it: a full <see cref="Set"/> gets the full breakdown, while a
/// <see cref="SetReference"/> (embedded in a card, or a search-sets result)
/// only ever carries <see cref="Total"/> and <see cref="Official"/>.
/// </summary>
public sealed record CardCount
{
    public int? Total { get; init; }

    /// <summary>Cards officially numbered within the set (excludes secret/bonus cards TCGdex still catalogs).</summary>
    public int? Official { get; init; }

    public int? FirstEd { get; init; }

    public int? Holo { get; init; }

    public int? Normal { get; init; }

    public int? Reverse { get; init; }
}
