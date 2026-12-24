namespace EntitleForge.Admin.Portal;

/// <summary>
/// Names used by the customer portal's authentication.
/// </summary>
public static class PortalDefaults
{
    /// <summary>
    /// The customer cookie's authentication scheme, separate from staff sign-in.
    /// </summary>
    public const string Scheme = "Portal";

    /// <summary>
    /// The authorization policy for signed-in customers.
    /// </summary>
    public const string Policy = "PortalCustomer";

    /// <summary>
    /// The claim type holding the customer's normalized email address.
    /// </summary>
    public const string EmailClaim = "portal_email";

    /// <summary>
    /// The rate limiting policy for the portal's form posts.
    /// </summary>
    public const string RateLimitPolicy = "portal-sign-in";
}
