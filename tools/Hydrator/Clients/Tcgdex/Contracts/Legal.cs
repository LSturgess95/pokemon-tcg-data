namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>Tournament legality, on both a <see cref="Card"/> and a <see cref="Set"/>.</summary>
public sealed record Legal
{
    public bool? Standard { get; init; }

    public bool? Expanded { get; init; }
}
