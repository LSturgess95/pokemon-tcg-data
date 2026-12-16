namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>The series a <see cref="Set"/> belongs to (e.g. "Sword &amp; Shield"), as embedded in a set.</summary>
public sealed record SerieReference
{
    public required string Id { get; init; }

    public required string Name { get; init; }
}
