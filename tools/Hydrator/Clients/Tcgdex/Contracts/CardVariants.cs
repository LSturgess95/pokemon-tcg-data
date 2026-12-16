namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>Which print variants of a card exist.</summary>
public sealed record CardVariants
{
    public bool? FirstEdition { get; init; }

    public bool? Holo { get; init; }

    public bool? Normal { get; init; }

    public bool? Reverse { get; init; }

    public bool? WPromo { get; init; }
}
