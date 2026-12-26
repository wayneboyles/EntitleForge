namespace EntitleForge.Admin.Api;

/// <summary>
/// Settings under "Api" in appsettings.json.
/// </summary>
public sealed class ApiOptions
{
    /// <summary>
    /// Refuse keys sent over plain HTTP, except from this machine. Leave on: a key sent in clear text is compromised.
    /// </summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>
    /// Optional dedicated port for the API. Requests arriving on it can only reach /api, so it can be exposed to a checkout
    /// server while the admin UI stays on a localhost-only port. The port must also be listed in "Urls".
    /// </summary>
    public int? Port { get; set; }

    /// <summary>
    /// The address installed apps use to reach this server for online license checks, such as https://licensing.example.com/.
    /// It goes into the generated ProductLicense.cs of products with online checks on. Apps call /api/v1/licenses/check under it.
    /// </summary>
    public string? PublicUrl { get; set; }

    /// <summary>
    /// Requests per minute per source address.
    /// </summary>
    public int RateLimitPerMinute { get; set; } = 120;

    /// <summary>
    /// Reverse proxies whose X-Forwarded-For / X-Forwarded-Proto headers are trusted: IP addresses, or ranges such as
    /// 172.18.0.0/16. Anything in a range can claim any visitor address, so only use a range that visitors can't connect from.
    /// </summary>
    public string[] KnownProxies { get; set; } = [];
}
