namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>
/// A set, in the shape TCGdex embeds it in a <see cref="Card"/> and returns it
/// from the sets search endpoint — as opposed to the fuller <see cref="Set"/>
/// document you get from fetching one set by id.
/// </summary>
public sealed record SetReference
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Logo { get; init; }

    public string? Symbol { get; init; }

    public CardCount? CardCount { get; init; }
}
