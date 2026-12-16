using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace Hydrator.Clients.Tcgdex;

/// <summary>Creates a <see cref="TcgdexClient"/> without dependency injection.</summary>
public static class TcgdexClientFactory
{
    public static TcgdexClient Create(ILogger<TcgdexClient> logger, TcgdexOptions? options = null)
    {
        options ??= new TcgdexOptions();

        var handler = new SocketsHttpHandler
        {
            // api.tcgdex.net resolves to both an IPv6 and an IPv4 address, and on
            // networks where the IPv6 route is a black hole (dropped, not refused),
            // .NET's default connection attempt stalls for the OS's full TCP
            // connect-retry timeout (~21s) before it ever tries the IPv4 address
            // that actually works. Forcing IPv4 sidesteps the bad address entirely.
            ConnectCallback = async (context, cancellationToken) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, AddressFamily.InterNetwork, cancellationToken)
                    .ConfigureAwait(false);

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            MaxConnectionsPerServer = 8,
        };

        // Must end with a trailing slash for relative request URIs to resolve
        // by appending rather than replacing the /v2 path segment.
        var baseUrl = options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/";
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(baseUrl, UriKind.Absolute) };

        return new TcgdexClient(httpClient, options, logger);
    }
}
