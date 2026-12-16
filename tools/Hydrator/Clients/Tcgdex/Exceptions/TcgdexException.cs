using System.Net;

namespace Hydrator.Clients.Tcgdex.Exceptions;

/// <summary>Base type for every exception <see cref="ITcgdexClient"/> can throw.</summary>
public abstract class TcgdexException : Exception
{
    protected TcgdexException(string message, HttpStatusCode? statusCode, string? apiError, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ApiError = apiError;
    }

    /// <summary>The HTTP status code TCGdex responded with, when the failure came from a response rather than a transport error.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>The message from the response body's <c>error</c> field, when one was returned.</summary>
    public string? ApiError { get; }
}
