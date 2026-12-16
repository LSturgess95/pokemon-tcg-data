namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>An energy type paired with a modifier value — used for a card's weaknesses.</summary>
public sealed record TypeValue
{
    public required string Type { get; init; }

    /// <summary>E.g. <c>"×2"</c> or <c>"-30"</c>.</summary>
    public string? Value { get; init; }
}
