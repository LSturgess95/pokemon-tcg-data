using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Hydrator.Clients.Tcgdex.Contracts;
using Hydrator.Clients.Tcgdex.Exceptions;

namespace Hydrator.Clients.Tcgdex;

/// <inheritdoc cref="ITcgdexClient" />
public sealed class TcgdexClient(HttpClient httpClient, TcgdexOptions options, ILogger<TcgdexClient> logger) : ITcgdexClient
{
    public async Task<Card> GetCardAsync(
        string cardId,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);

        var requestUri = $"{ResolveLanguage(language)}/cards/{Uri.EscapeDataString(cardId)}";
        return await SendGetRequestAsync<Card>(requestUri, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Set> GetSetAsync(
        string setId,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(setId);

        var requestUri = $"{ResolveLanguage(language)}/sets/{Uri.EscapeDataString(setId)}";
        return await SendGetRequestAsync<Set>(requestUri, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SetReference>> SearchSetsAsync(
        SearchSetsOptions? options = null,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQueryString(
            ("name", options?.Name),
            ("sort:field", options?.SortField),
            ("sort:order", options?.SortOrder?.ToQueryValue()),
            ("pagination:page", options?.Page?.ToString(CultureInfo.InvariantCulture)),
            ("pagination:itemsPerPage", options?.ItemsPerPage?.ToString(CultureInfo.InvariantCulture)));

        var requestUri = $"{ResolveLanguage(language)}/sets{query}";
        return await SendGetRequestAsync<List<SetReference>>(requestUri, cancellationToken).ConfigureAwait(false);
    }

    private string ResolveLanguage(string? language)
        => string.IsNullOrWhiteSpace(language) ? options.DefaultLanguage : language;

    private async Task<TResult> SendGetRequestAsync<TResult>(string requestUri, CancellationToken cancellationToken)
    {
        TcgdexClientLog.RequestStarted(logger, HttpMethod.Get, requestUri);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.GetAsync(requestUri, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // TaskCanceledException also covers a client-side timeout (HttpClient.Timeout),
            // which is why it's caught here too even though it's not itself a network error.
            TcgdexClientLog.RequestException(logger, ex, requestUri);
            throw new TcgdexRequestException($"Failed to reach TCGdex for '{requestUri}'.", innerException: ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                await ThrowForFailureAsync(response, requestUri, cancellationToken).ConfigureAwait(false);
            }

            try
            {
                var result = await response.Content.ReadFromJsonAsync<TResult>(TcgdexJsonOptions.Instance, cancellationToken).ConfigureAwait(false);
                return result ?? throw new TcgdexRequestException($"TCGdex returned an empty body for '{requestUri}'.", response.StatusCode);
            }
            catch (JsonException ex)
            {
                TcgdexClientLog.ResponseParsingFailed(logger, ex, requestUri);
                throw new TcgdexRequestException($"TCGdex returned a response for '{requestUri}' that could not be parsed.", response.StatusCode, innerException: ex);
            }
        }
    }

    private async Task ThrowForFailureAsync(HttpResponseMessage response, string requestUri, CancellationToken cancellationToken)
    {
        string? apiError = null;
        try
        {
            var error = await response.Content.ReadFromJsonAsync<TcgdexErrorResponse>(TcgdexJsonOptions.Instance, cancellationToken).ConfigureAwait(false);
            apiError = error?.Error;
        }
        catch (JsonException)
        {
            // Body wasn't the expected { error } shape (or was empty) — fall through
            // and raise the exception below without a server-provided message.
        }

        TcgdexClientLog.RequestFailed(logger, requestUri, (int)response.StatusCode, apiError);

        throw response.StatusCode switch
        {
            HttpStatusCode.NotFound => new TcgdexNotFoundException($"TCGdex has no resource at '{requestUri}'.", apiError),
            HttpStatusCode.TooManyRequests => new TcgdexRateLimitException($"TCGdex rate limit reached calling '{requestUri}'.", apiError),
            _ => new TcgdexRequestException($"TCGdex returned {(int)response.StatusCode} for '{requestUri}'.", response.StatusCode, apiError),
        };
    }

    private static string BuildQueryString(params (string Key, string? Value)[] parameters)
    {
        List<string>? pairs = null;
        foreach (var (key, value) in parameters)
        {
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            pairs ??= [];
            pairs.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
        }

        return pairs is null ? string.Empty : "?" + string.Join('&', pairs);
    }
}

file static class QueryValueExtensions
{
    public static string ToQueryValue(this SortOrder sortOrder) => sortOrder switch
    {
        SortOrder.Ascending => "ASC",
        SortOrder.Descending => "DESC",
        _ => throw new ArgumentOutOfRangeException(nameof(sortOrder), sortOrder, null),
    };
}
