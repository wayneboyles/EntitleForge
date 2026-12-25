using System.Security.Claims;
using System.Text.Encodings.Web;

using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Utils;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Api.Authentication;

/// <summary>
/// Authenticates "Authorization: Bearer lak_..." (or "X-Api-Key: lak_...") against <see cref="ApiKeyService"/>.
/// It only runs for endpoints whose policy names this scheme, so the admin's sign-in cookie can never call the API.
/// </summary>
/// <param name="options">The scheme's options.</param>
/// <param name="loggerFactory">Creates the handler's logger.</param>
/// <param name="encoder">The URL encoder.</param>
/// <param name="keys">Checks presented keys.</param>
/// <param name="apiOptions">API settings, for <see cref="ApiOptions.RequireHttps"/>.</param>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory loggerFactory, UrlEncoder encoder,
    ApiKeyService keys, IOptions<ApiOptions> apiOptions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    /// <summary>
    /// Reads the key from the request and, when it is valid, signs the caller in with its permissions and products as claims.
    /// </summary>
    /// <returns>The result: no key, a failure, or the authenticated API client.</returns>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var presented = ReadKey(Request);
        if (presented is null)
        {
            return AuthenticateResult.NoResult();
        }

        var remote = Context.Connection.RemoteIpAddress;
        if (apiOptions.Value.RequireHttps && !Request.IsHttps && !LocalRequest.IsLocal(Context))
        {
            Logger.LogWarning("Refused an API key sent over plain HTTP from {Remote}. Treat that key as exposed.", remote);
            return AuthenticateResult.Fail("HTTPS is required.");
        }

        var (client, failure) = await keys.AuthenticateAsync(presented, remote);
        if (client is null)
        {
            Logger.LogWarning("API authentication failed from {Remote}: {Reason}", remote, failure);
            return AuthenticateResult.Fail("Invalid API key.");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, client.Id.ToString()),
            new(ClaimTypes.Name, "api:" + client.Name),
        };
        foreach (var scope in Enum.GetValues<ApiScopes>().Where(s => s != ApiScopes.None && client.Scopes.HasFlag(s)))
        {
            claims.Add(new(ApiKeyDefaults.ScopeClaim, ApiKeyDefaults.ScopeName(scope)));
        }

        if (client.AllProducts)
        {
            claims.Add(new(ApiKeyDefaults.ProductClaim, ApiKeyDefaults.AllProducts));
        }
        else
        {
            claims.AddRange(client.ProductIds.Select(id => new Claim(ApiKeyDefaults.ProductClaim, id.ToString())));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, ApiKeyDefaults.Scheme));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, ApiKeyDefaults.Scheme));
    }

    /// <summary>
    /// Answers 401 with a problem details body explaining how to authenticate.
    /// </summary>
    /// <param name="properties">The authentication properties.</param>
    /// <returns>A task that completes when the response is written.</returns>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
        await Results.Problem(statusCode: 401, title: "Unauthorized",
            detail: "Send a valid API key over HTTPS: \"Authorization: Bearer lak_...\".").ExecuteAsync(Context);
    }

    /// <summary>
    /// Answers 403 with a problem details body when the key lacks the permission the request needs.
    /// </summary>
    /// <param name="properties">The authentication properties.</param>
    /// <returns>A task that completes when the response is written.</returns>
    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        await Results.Problem(statusCode: 403, title: "Forbidden",
            detail: "This API key doesn't have the permission this request needs.").ExecuteAsync(Context);
    }

    private static string? ReadKey(HttpRequest request)
    {
        var auth = request.Headers.Authorization.ToString();
        if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return auth[7..].Trim();
        }

        var header = request.Headers["X-Api-Key"].ToString();
        return string.IsNullOrWhiteSpace(header) ? null : header.Trim();
    }
}
