namespace EntitleForge.Admin.Identity;

/// <summary>
/// The built-in roles. Each user has one. They nest: an Administrator can do everything an Issuer can,
/// and an Issuer everything a Viewer can. Pages check <see cref="Policies"/>, not role names.
/// </summary>
public static class Roles
{
    /// <summary>
    /// Everything, including users, products, features, editions and signing keys.
    /// </summary>
    public const string Administrator = "Administrator";

    /// <summary>
    /// Manages customers and issues and revokes licenses. Sees the product catalog read-only.
    /// </summary>
    public const string Issuer = "Issuer";

    /// <summary>
    /// Read-only access. Can't see license key text.
    /// </summary>
    public const string Viewer = "Viewer";

    /// <summary>
    /// Every role, most powerful first.
    /// </summary>
    public static readonly string[] All = [Administrator, Issuer, Viewer];

    /// <summary>
    /// Describes what a role may do, for the Users page.
    /// </summary>
    /// <param name="role">The role name.</param>
    /// <returns>A short description, or the role name itself when it is not a built-in role.</returns>
    public static string Describe(string role) => role switch
    {
        Administrator => "Everything, including users, API keys, products, signing keys and settings",
        Issuer => "Customers and licenses; products read-only",
        Viewer => "Read-only; license keys hidden",
        _ => role,
    };
}
