using System.Net;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Tells requests made on this machine from those a reverse proxy on this machine passes on.
/// </summary>
public static class LocalRequest
{
    // Headers that reverse proxies add. The forwarded headers middleware removes X-Forwarded-For and X-Forwarded-Proto
    // once it has applied them, so one that is still there came through a proxy that Api:KnownProxies doesn't list.
    private static readonly string[] ProxyHeaders = ["X-Forwarded-For", "X-Forwarded-Proto", "X-Forwarded-Host", "X-Real-IP", "Forwarded"];

    /// <summary>
    /// Checks whether a request was made on this machine. When in doubt the answer is false: also for a connection
    /// without an address, such as one through a Unix socket.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <returns>True when it came directly from this machine.</returns>
    public static bool IsLocal(HttpContext context) => IsFromLoopback(context) && !HasProxyHeader(context);

    /// <summary>
    /// Checks whether a request came through a proxy on this machine that is not set in Api:KnownProxies, so the
    /// visitor's real address is unknown.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <returns>True when it came through such a proxy.</returns>
    public static bool IsFromUnknownProxy(HttpContext context) => IsFromLoopback(context) && HasProxyHeader(context);

    private static bool IsFromLoopback(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote);

    private static bool HasProxyHeader(HttpContext context) => ProxyHeaders.Any(context.Request.Headers.ContainsKey);
}
