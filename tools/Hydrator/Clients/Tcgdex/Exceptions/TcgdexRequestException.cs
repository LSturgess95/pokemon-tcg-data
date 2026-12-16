using System.Net;

namespace Hydrator.Clients.Tcgdex.Exceptions;

/// <summary>
/// Catch-all for anything else that went wrong talking to TCGdex: a server
/// error (5xx), a network/timeout failure, or a response whose shape didn't
/// match what was expected.
/// </summary>
public sealed class TcgdexRequestException(string message, HttpStatusCode? statusCode = null, string? apiError = null, Exception? innerException = null)
    : TcgdexException(message, statusCode, apiError, innerException);
