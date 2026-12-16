using Hydrator.Clients.Tcgdex.Contracts;
using Hydrator.Clients.Tcgdex.Exceptions;

namespace Hydrator.Clients.Tcgdex;

/// <summary>
/// Client for the card and set endpoints of the TCGdex REST API
/// (<see href="https://tcgdex.dev" />) — a free, multilingual Pokémon TCG
/// database. No API key is required.
/// </summary>
/// <remarks>
/// Every method can throw <see cref="TcgdexNotFoundException"/> (404, where
/// applicable), <see cref="TcgdexRateLimitException"/> (429), or
/// <see cref="TcgdexRequestException"/> for anything else that went wrong
/// (5xx, network/timeout failures, or an unexpected response shape).
/// </remarks>
public interface ITcgdexClient
{
    /// <summary>Gets a single card by its id, e.g. <c>"swsh3-136"</c>.</summary>
    /// <param name="language">ISO language code, e.g. <c>"en"</c> or <c>"fr"</c>. Defaults to the client's configured default language.</param>
    Task<Card> GetCardAsync(
        string cardId,
        string? language = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a single set by its id, e.g. <c>"swsh3"</c>.</summary>
    /// <param name="language">ISO language code, e.g. <c>"en"</c> or <c>"fr"</c>. Defaults to the client's configured default language.</param>
    Task<Set> GetSetAsync(
        string setId,
        string? language = null,
        CancellationToken cancellationToken = default);

    /// <summary>Searches sets, optionally filtered/sorted/paginated. With no options, returns every set.</summary>
    /// <param name="language">ISO language code, e.g. <c>"en"</c> or <c>"fr"</c>. Defaults to the client's configured default language.</param>
    Task<IReadOnlyList<SetReference>> SearchSetsAsync(
        SearchSetsOptions? options = null,
        string? language = null,
        CancellationToken cancellationToken = default);
}
