using System.Net;

namespace Shared;

/// <summary>The run can't sensibly continue: Scrydex is blocking requests or keeps failing.</summary>
public sealed class StopCrawlException(string message) : Exception(message);

/// <summary>
/// Sends one request at a time, at least <c>delay</c> apart. Backs off on "too many requests",
/// server errors and network failures, and stops the run if Scrydex blocks or keeps failing.
/// </summary>
public sealed class ThrottledClient(TimeSpan delay, Action<string> log)
{
    // Waits before each retry; the run stops after the last one.
    static readonly TimeSpan[] Backoff = [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(8)];

    readonly HttpClient http = CreateHttpClient();
    DateTime lastRequest = DateTime.MinValue;

    public int Requests { get; private set; }

    static HttpClient CreateHttpClient()
    {
        var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(60),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
        return http;
    }

    /// <summary>Fetches a page as text; null on 404.</summary>
    public Task<string?> GetStringAsync(string url, CancellationToken ct) => GetAsync(url, c => c.ReadAsStringAsync(ct), ct);

    /// <summary>Fetches a file; null on 404.</summary>
    public Task<byte[]?> GetBytesAsync(string url, CancellationToken ct) => GetAsync(url, c => c.ReadAsByteArrayAsync(ct), ct);

    async Task<T?> GetAsync<T>(string url, Func<HttpContent, Task<T>> read, CancellationToken ct) where T : class
    {
        for (var attempt = 0; ; attempt++)
        {
            var wait = lastRequest + delay - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            lastRequest = DateTime.UtcNow;
            Requests++;

            string problem;
            TimeSpan? retryAfter = null;
            try
            {
                using var response = await http.GetAsync(url, ct);
                if (response.IsSuccessStatusCode) return await read(response.Content);
                if (response.StatusCode == HttpStatusCode.NotFound) return null;
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                    throw new StopCrawlException($"HTTP {(int)response.StatusCode} for {url}: Scrydex appears to be blocking requests.");
                if ((int)response.StatusCode != 429 && (int)response.StatusCode < 500)
                    throw new StopCrawlException($"unexpected HTTP {(int)response.StatusCode} for {url}.");
                problem = $"HTTP {(int)response.StatusCode}";
                retryAfter = response.Headers.RetryAfter?.Delta;
            }
            catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested))
            {
                problem = e is TaskCanceledException ? "timed out" : e.Message;
            }

            if (attempt >= Backoff.Length)
                throw new StopCrawlException($"{url} still failing after {Backoff.Length} retries ({problem}).");
            var pause = retryAfter > Backoff[attempt] ? retryAfter.Value : Backoff[attempt];
            log($"  {problem} for {url}; waiting {pause.TotalSeconds:0}s before retry {attempt + 1}/{Backoff.Length}.");
            await Task.Delay(pause, ct);
        }
    }
}
