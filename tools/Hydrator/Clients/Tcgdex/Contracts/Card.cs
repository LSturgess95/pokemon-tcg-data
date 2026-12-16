namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>A single Pokémon TCG card.</summary>
public sealed record Card
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>E.g. <c>"Pokemon"</c>.</summary>
    public string? Category { get; init; }

    public string? Illustrator { get; init; }

    /// <summary>Base image URL with no file extension — see TCGdex's image docs for the quality/format suffix to append.</summary>
    public string? Image { get; init; }

    /// <summary>The card's number within its set, e.g. <c>"136"</c>.</summary>
    public string? LocalId { get; init; }

    public string? Rarity { get; init; }

    public SetReference? Set { get; init; }

    public CardVariants? Variants { get; init; }

    public int? Hp { get; init; }

    public IReadOnlyList<string>? Types { get; init; }

    public string? EvolveFrom { get; init; }

    /// <summary>The card's rules/flavor text.</summary>
    public string? Description { get; init; }

    public string? Stage { get; init; }

    public IReadOnlyList<TypeValue>? Weaknesses { get; init; }

    public int? Retreat { get; init; }

    public string? RegulationMark { get; init; }

    public Legal? Legal { get; init; }
}
