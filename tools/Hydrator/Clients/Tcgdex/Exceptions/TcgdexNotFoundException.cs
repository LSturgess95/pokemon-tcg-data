using System.Net;

namespace Hydrator.Clients.Tcgdex.Exceptions;

/// <summary>The requested card or set does not exist (HTTP 404).</summary>
public sealed class TcgdexNotFoundException(string message, string? apiError, Exception? innerException = null)
    : TcgdexException(message, HttpStatusCode.NotFound, apiError, innerException);
