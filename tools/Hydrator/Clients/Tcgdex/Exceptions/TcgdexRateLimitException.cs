using System.Net;

namespace Hydrator.Clients.Tcgdex.Exceptions;

/// <summary>Too many requests (HTTP 429). Not explicitly documented by TCGdex, but guarded against defensively as a free, shared API.</summary>
public sealed class TcgdexRateLimitException(string message, string? apiError, Exception? innerException = null)
    : TcgdexException(message, HttpStatusCode.TooManyRequests, apiError, innerException);
