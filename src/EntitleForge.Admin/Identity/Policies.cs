namespace EntitleForge.Admin.Identity;

/// <summary>
/// What a user may do. Add a policy here (and in <see cref="IdentitySetup"/>) when a new kind of permission is needed,
/// rather than checking role names in pages. That keeps a future role (e.g. "Support") a one-line change.
/// </summary>
public static class Policies
{
    /// <summary>
    /// Create, change and delete user accounts.
    /// </summary>
    public const string ManageUsers = nameof(ManageUsers);

    /// <summary>
    /// Change products, features, editions and signing keys.
    /// </summary>
    public const string ManageCatalog = nameof(ManageCatalog);

    /// <summary>
    /// Manage customers, and issue and revoke licenses.
    /// </summary>
    public const string IssueLicenses = nameof(IssueLicenses);

    /// <summary>
    /// See license key text.
    /// </summary>
    public const string ViewLicenseKeys = nameof(ViewLicenseKeys);

    /// <summary>
    /// Create and revoke API keys, and read the OpenAPI document.
    /// </summary>
    public const string ManageApiKeys = nameof(ManageApiKeys);

    /// <summary>
    /// Change the app's settings and see the server's status.
    /// </summary>
    public const string ManageSettings = nameof(ManageSettings);
}
