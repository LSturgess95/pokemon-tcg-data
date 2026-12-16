namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>The body TCGdex returns on a non-2xx response, e.g. <c>{ "error": "Endpoint or id not found" }</c>.</summary>
public sealed record TcgdexErrorResponse
{
    public string? Error { get; init; }
}
