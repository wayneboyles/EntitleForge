using EntitleForge.Admin.Data;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// Creates and manages local accounts. Each operation runs in its own DI scope, so a long-lived Blazor
/// circuit never works from a stale, shared DbContext.
/// </summary>
/// <param name="scopeFactory">Creates a scope per operation.</param>
/// <param name="current">The signed-in user, whose permission is checked.</param>
/// <param name="setupCode">The code first-run setup asks for.</param>
/// <param name="logger">The logger.</param>
public sealed class UserAdminService(IServiceScopeFactory scopeFactory, CurrentUser current, SetupCode setupCode, ILogger<UserAdminService> logger)
{
    private static readonly SemaphoreSlim FirstUserLock = new(1, 1);

    // ----- used without a signed-in user (startup, first-run setup, console recovery) -----

    /// <summary>
    /// Creates the built-in roles that don't exist yet. Runs at startup.
    /// </summary>
    /// <returns>A task that completes when the roles exist.</returns>
    public async Task EnsureRolesAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                Check(await roles.CreateAsync(new IdentityRole(role)));
            }
        }
    }

    /// <summary>
    /// Checks whether any account exists yet.
    /// </summary>
    /// <returns>True once the first account has been created.</returns>
    public async Task<bool> AnyUsersAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>().Users.AnyAsync();
    }

    /// <summary>
    /// Creates the first Administrator. Refuses once any account exists, so the setup page can't be reused.
    /// </summary>
    /// <param name="code">The code from the setup file (<see cref="SetupCode"/>).</param>
    /// <param name="userName">The new account's user name.</param>
    /// <param name="displayName">An optional friendly name.</param>
    /// <param name="password">The password.</param>
    /// <returns>A task that completes when the account exists.</returns>
    /// <exception cref="InvalidOperationException">An account already exists.</exception>
    /// <exception cref="ArgumentException">The setup code, user name or password was refused.</exception>
    public async Task CreateFirstAdministratorAsync(string? code, string userName, string? displayName, string password)
    {
        await FirstUserLock.WaitAsync();
        try
        {
            if (await AnyUsersAsync())
            {
                throw new InvalidOperationException("Setup has already been completed. Sign in instead.");
            }

            if (!setupCode.Matches(code))
            {
                logger.LogWarning("First-run setup was refused: wrong setup code");
                throw new ArgumentException($"That setup code is wrong. Use the one in {SetupCode.FileName}. It changes each time the app starts.");
            }

            await CreateCoreAsync(userName, displayName, password, Roles.Administrator);
            setupCode.Delete();
            logger.LogWarning("Created the first administrator account {User} through the setup page", userName);
        }
        finally { FirstUserLock.Release(); }
    }

    /// <summary>
    /// Recovery from the command line (<c>--reset-admin &lt;name&gt;</c>): creates the account, or resets its password,
    /// makes it an Administrator, re-enables it and turns off two-factor authentication. Anyone who can run the tool on this machine can already read its data.
    /// </summary>
    /// <param name="userName">The account to create or reset.</param>
    /// <param name="password">The new password.</param>
    /// <returns>A task that completes when the account is an enabled Administrator.</returns>
    /// <exception cref="ArgumentException">The user name or password was refused.</exception>
    public async Task ResetAdministratorAsync(string userName, string password)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await users.FindByNameAsync(userName);
        if (user is null)
        {
            await CreateCoreAsync(userName, null, password, Roles.Administrator);
            return;
        }
        await SetPasswordCoreAsync(users, user, password);
        await SetRoleCoreAsync(users, user, Roles.Administrator);
        await users.TurnOffTwoFactorAsync(user);
        Check(await users.SetLockoutEndDateAsync(user, null));
        Check(await users.ResetAccessFailedCountAsync(user));
        Check(await users.UpdateSecurityStampAsync(user));
    }

    // ----- used by the Users page; every call checks the caller is allowed to manage users -----

    /// <summary>
    /// Lists every account with its role and state.
    /// </summary>
    /// <returns>The accounts, by user name.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    public async Task<List<UserRow>> ListAsync()
    {
        await current.RequireAsync(Policies.ManageUsers);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AdminDbContext>();

        var roleByUser = await (from ur in db.UserRoles
                                join r in db.Roles on ur.RoleId equals r.Id
                                select new { ur.UserId, r.Name }).ToListAsync();
        var users = await db.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync();
        return users.Select(u => new UserRow(
            u.Id, u.UserName ?? "", u.DisplayName, u.Email,
            BestRole(roleByUser.Where(x => x.UserId == u.Id).Select(x => x.Name!)),
            u.IsDisabled,
            !u.IsDisabled && u.LockoutEnd > DateTimeOffset.UtcNow ? u.LockoutEnd : null,
            u.TwoFactorEnabled, u.LastSignInUtc, u.CreatedUtc)).ToList();
    }

    /// <summary>
    /// Creates an account.
    /// </summary>
    /// <param name="userName">The new account's user name.</param>
    /// <param name="displayName">An optional friendly name.</param>
    /// <param name="password">The password.</param>
    /// <param name="role">One of <see cref="Roles"/>.</param>
    /// <returns>A task that completes when the account exists.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    /// <exception cref="ArgumentException">The user name, password or role was refused.</exception>
    public async Task CreateAsync(string userName, string? displayName, string password, string role)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        await CreateCoreAsync(userName, displayName, password, role);
        logger.LogInformation("{Actor} created user {User} with role {Role}", actor, userName, role);
    }

    /// <summary>
    /// Changes an account's display name and role. Their open sessions pick up the new role.
    /// </summary>
    /// <param name="id">The user id.</param>
    /// <param name="displayName">The new friendly name, or empty for none.</param>
    /// <param name="role">One of <see cref="Roles"/>.</param>
    /// <returns>A task that completes when the account is updated.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    /// <exception cref="InvalidOperationException">It would leave no enabled Administrator.</exception>
    public async Task UpdateAsync(string id, string? displayName, string role)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await FindAsync(users, id);

        if (role != Roles.Administrator)
        {
            await EnsureNotLastAdministratorAsync(users, user, "remove the Administrator role from");
        }

        user.DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        Check(await users.UpdateAsync(user));
        await SetRoleCoreAsync(users, user, role);
        logger.LogInformation("{Actor} updated user {User} (role {Role})", actor, user.UserName, role);
    }

    /// <summary>
    /// Sets a new password and clears any temporary lockout.
    /// </summary>
    /// <param name="id">The user id.</param>
    /// <param name="newPassword">The new password.</param>
    /// <returns>A task that completes when the password is set.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    /// <exception cref="ArgumentException">The password was refused.</exception>
    public async Task ResetPasswordAsync(string id, string newPassword)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await FindAsync(users, id);
        await SetPasswordCoreAsync(users, user, newPassword);
        if (!user.IsDisabled)
        {
            Check(await users.SetLockoutEndDateAsync(user, null));
        }

        Check(await users.ResetAccessFailedCountAsync(user));
        logger.LogInformation("{Actor} reset the password of {User}", actor, user.UserName);
    }

    /// <summary>
    /// Disables or re-enables an account. Disabling signs out its open sessions.
    /// </summary>
    /// <param name="id">The user id.</param>
    /// <param name="disabled">True to disable, false to enable.</param>
    /// <returns>A task that completes when the account is updated.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    /// <exception cref="InvalidOperationException">It is the user's own account, or the last enabled Administrator.</exception>
    public async Task SetDisabledAsync(string id, bool disabled)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await FindAsync(users, id);
        if (disabled)
        {
            if (id == await current.GetIdAsync())
            {
                throw new InvalidOperationException("You can't disable your own account.");
            }

            await EnsureNotLastAdministratorAsync(users, user, "disable");
        }
        Check(await users.SetLockoutEndDateAsync(user, disabled ? DateTimeOffset.MaxValue : null));
        if (!disabled)
        {
            Check(await users.ResetAccessFailedCountAsync(user));
        }

        Check(await users.UpdateSecurityStampAsync(user)); // signs out their open sessions
        logger.LogInformation("{Actor} {Action} user {User}", actor, disabled ? "disabled" : "enabled", user.UserName);
    }

    /// <summary>
    /// Ends a temporary lockout after too many wrong passwords. Does nothing for a disabled account.
    /// </summary>
    /// <param name="id">The user id.</param>
    /// <returns>A task that completes when the account is unlocked.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    public async Task UnlockAsync(string id)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await FindAsync(users, id);
        if (user.IsDisabled)
        {
            return;
        }

        Check(await users.SetLockoutEndDateAsync(user, null));
        Check(await users.ResetAccessFailedCountAsync(user));
        logger.LogInformation("{Actor} unlocked user {User}", actor, user.UserName);
    }

    /// <summary>
    /// Turns off two-factor authentication for someone who lost their phone and recovery codes. Signs out their open sessions.
    /// </summary>
    /// <param name="id">The user id.</param>
    /// <returns>A task that completes when the password alone is enough to sign in.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    /// <exception cref="InvalidOperationException">It is the user's own account: the profile page asks for the password first.</exception>
    public async Task TurnOffTwoFactorAsync(string id)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        if (id == await current.GetIdAsync())
        {
            throw new InvalidOperationException("Turn off two-factor authentication for your own account on your profile page.");
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await FindAsync(users, id);
        await users.TurnOffTwoFactorAsync(user);
        logger.LogWarning("{Actor} turned off two-factor authentication for {User}", actor, user.UserName);
    }

    /// <summary>
    /// Deletes an account.
    /// </summary>
    /// <param name="id">The user id.</param>
    /// <returns>A task that completes when the account is deleted.</returns>
    /// <exception cref="UnauthorizedAccessException">The signed-in user may not manage users.</exception>
    /// <exception cref="InvalidOperationException">It is the user's own account, or the last enabled Administrator.</exception>
    public async Task DeleteAsync(string id)
    {
        var actor = await current.RequireAsync(Policies.ManageUsers);
        if (id == await current.GetIdAsync())
        {
            throw new InvalidOperationException("You can't delete your own account.");
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = await FindAsync(users, id);
        await EnsureNotLastAdministratorAsync(users, user, "delete");
        Check(await users.DeleteAsync(user));
        logger.LogInformation("{Actor} deleted user {User}", actor, user.UserName);
    }

    // ----- helpers -----

    private async Task CreateCoreAsync(string userName, string? displayName, string password, string role)
    {
        if (!Roles.All.Contains(role))
        {
            throw new ArgumentException("Choose a role.");
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var user = new AdminUser
        {
            UserName = userName.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
        };
        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, role));
    }

    private static async Task SetPasswordCoreAsync(UserManager<AdminUser> users, AdminUser user, string password)
    {
        // Validate first, so a weak password doesn't leave the account with none.
        foreach (var v in users.PasswordValidators)
        {
            Check(await v.ValidateAsync(users, user, password));
        }

        if (await users.HasPasswordAsync(user))
        {
            Check(await users.RemovePasswordAsync(user));
        }

        Check(await users.AddPasswordAsync(user, password));
    }

    private static async Task SetRoleCoreAsync(UserManager<AdminUser> users, AdminUser user, string role)
    {
        if (!Roles.All.Contains(role))
        {
            throw new ArgumentException("Choose a role.");
        }

        var existing = await users.GetRolesAsync(user);
        if (existing.Count == 1 && existing[0] == role)
        {
            return;
        }

        if (existing.Count > 0)
        {
            Check(await users.RemoveFromRolesAsync(user, existing));
        }

        Check(await users.AddToRoleAsync(user, role));
        Check(await users.UpdateSecurityStampAsync(user)); // their open sessions pick up the new role
    }

    private static async Task EnsureNotLastAdministratorAsync(UserManager<AdminUser> users, AdminUser user, string action)
    {
        if (!await users.IsInRoleAsync(user, Roles.Administrator) || user.IsDisabled)
        {
            return;
        }

        var others = (await users.GetUsersInRoleAsync(Roles.Administrator)).Count(u => u.Id != user.Id && !u.IsDisabled);
        if (others == 0)
        {
            throw new InvalidOperationException($"You can't {action} the last enabled Administrator.");
        }
    }

    private static async Task<AdminUser> FindAsync(UserManager<AdminUser> users, string id) =>
        await users.FindByIdAsync(id) ?? throw new ArgumentException("That user no longer exists.");

    private static string BestRole(IEnumerable<string> roles)
    {
        var set = roles.ToHashSet();
        return Roles.All.FirstOrDefault(set.Contains) ?? "(none)";
    }

    private static void Check(IdentityResult result) => result.ThrowIfFailed();
}
