using System.Security.Cryptography;

using EntitleForge.Admin.Data;
using EntitleForge.Keys;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// Stores accounts as Identity does, but encrypts the authenticator key and recovery codes. Identity keeps those as plain
/// text, so a copy of the database would be enough to make valid codes.
/// </summary>
/// <param name="db">The database.</param>
/// <param name="dp">Data Protection, which encrypts the values.</param>
/// <param name="logger">The logger.</param>
/// <param name="describer">Describes errors.</param>
public sealed class AdminUserStore(AdminDbContext db, IDataProtectionProvider dp, ILogger<AdminUserStore> logger, IdentityErrorDescriber? describer = null)
    : UserStore<AdminUser, IdentityRole, AdminDbContext>(db, describer)
{
    // Permanent: stored values can't be decrypted with another purpose.
    private const string Purpose = "EntitleForge.UserTokens.v1";

    // The names Identity's store uses. They are private there.
    internal const string Provider = "[AspNetUserStore]";
    internal const string AuthenticatorKey = "AuthenticatorKey";
    internal const string RecoveryCodes = "RecoveryCodes";

    /// <summary>
    /// Encrypts and stores a value.
    /// </summary>
    /// <param name="user">The account it belongs to.</param>
    /// <param name="loginProvider">Who issued it.</param>
    /// <param name="name">Its name.</param>
    /// <param name="value">The value.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the value is set.</returns>
    public override Task SetTokenAsync(AdminUser user, string loginProvider, string name, string? value, CancellationToken cancellationToken) =>
        base.SetTokenAsync(user, loginProvider, name, value is null ? null : Protector(user, name).Protect(value), cancellationToken);

    /// <summary>
    /// Reads and decrypts a value.
    /// </summary>
    /// <param name="user">The account it belongs to.</param>
    /// <param name="loginProvider">Who issued it.</param>
    /// <param name="name">Its name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The value, or null when there is none.</returns>
    public override async Task<string?> GetTokenAsync(AdminUser user, string loginProvider, string name, CancellationToken cancellationToken)
    {
        if (await base.GetTokenAsync(user, loginProvider, name, cancellationToken) is not { } stored)
        {
            return null;
        }

        try
        {
            return Protector(user, name).Unprotect(stored);
        }
        catch (CryptographicException)
        {
            logger.LogWarning("The {Name} of {User} can't be decrypted. The database was probably restored without its dp-keys folder", name, user.UserName);

            // Never null for the key: Identity skips the second step for an account without one, so the password alone would
            // be enough. No code matches a random key.
            return name == AuthenticatorKey ? Base32.Encode(RandomNumberGenerator.GetBytes(20), groupSize: 0) : null;
        }
    }

    // The user's id is part of the purpose, so a value copied to another account's row doesn't work there.
    private IDataProtector Protector(AdminUser user, string name) => dp.CreateProtector(Purpose, user.Id, name);
}
