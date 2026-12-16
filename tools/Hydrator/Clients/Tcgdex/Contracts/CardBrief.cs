namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>A card, in the abbreviated shape TCGdex embeds in a <see cref="Set"/>'s card list.</summary>
public sealed record CardBrief
{
    public required string Id { get; init; }

    public string? LocalId { get; init; }

    public required string Name { get; init; }

    /// <summary>Base image URL with no file extension — see TCGdex's image docs for the quality/format suffix to append.</summary>
    public string? Image { get; init; }
}
