using System.Net;

using EntitleForge.Admin.Utils;

using Microsoft.AspNetCore.Http;

namespace EntitleForge.Admin.Tests.Utils;

/// <summary>
/// Tests for <see cref="LocalRequest"/>, which decides who may use the portal and the API without HTTPS.
/// </summary>
public class LocalRequestTests
{
    /// <summary>
    /// A browser on this machine is local.
    /// </summary>
    /// <param name="address">The address it connects from.</param>
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public void A_direct_connection_from_this_machine_is_local(string address)
    {
        var context = CreateRequest(address);

        Assert.True(LocalRequest.IsLocal(context));
        Assert.False(LocalRequest.IsFromUnknownProxy(context));
    }

    /// <summary>
    /// A visitor that a proxy on this machine passes on is not local.
    /// </summary>
    /// <param name="header">The header the proxy added.</param>
    [Theory]
    [InlineData("X-Forwarded-For")]
    [InlineData("X-Forwarded-Proto")]
    [InlineData("X-Forwarded-Host")]
    [InlineData("X-Real-IP")]
    [InlineData("Forwarded")]
    public void A_request_through_an_unknown_proxy_is_not_local(string header)
    {
        var context = CreateRequest("127.0.0.1");
        context.Request.Headers[header] = "127.0.0.1";

        Assert.False(LocalRequest.IsLocal(context));
        Assert.True(LocalRequest.IsFromUnknownProxy(context));
    }

    /// <summary>
    /// Another machine, or a connection without an address (a Unix socket), is not local.
    /// </summary>
    /// <param name="address">The address, or null for none.</param>
    [Theory]
    [InlineData("203.0.113.9")]
    [InlineData(null)]
    public void Any_other_connection_is_not_local(string? address)
    {
        Assert.False(LocalRequest.IsLocal(CreateRequest(address)));
    }

    private static DefaultHttpContext CreateRequest(string? address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
        return context;
    }
}
