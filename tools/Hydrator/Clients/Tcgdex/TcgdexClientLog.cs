using Microsoft.Extensions.Logging;

namespace Hydrator.Clients.Tcgdex;

/// <summary>Source-generated log messages for <see cref="TcgdexClient"/>.</summary>
internal static partial class TcgdexClientLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Debug, Message = "Sending {Method} {RequestUri} to TCGdex")]
    public static partial void RequestStarted(ILogger logger, HttpMethod method, string requestUri);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "TCGdex request {RequestUri} failed with {StatusCode}: {ApiError}")]
    public static partial void RequestFailed(ILogger logger, string requestUri, int statusCode, string? apiError);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "TCGdex request {RequestUri} threw an unexpected exception")]
    public static partial void RequestException(ILogger logger, Exception exception, string requestUri);

    [LoggerMessage(EventId = 4, Level = LogLevel.Error, Message = "TCGdex response for {RequestUri} could not be parsed")]
    public static partial void ResponseParsingFailed(ILogger logger, Exception exception, string requestUri);
}
