using System.Security.Claims;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Identity;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EntitleForge.Admin.Tests.Identity;

/// <summary>
/// Tests for two-factor authentication of staff accounts: how its secrets are stored, and how it is turned off.
/// </summary>
public sealed class TwoFactorTests : IAsyncLifetime
{
    private const string Password = "correct horse battery";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly List<ServiceProvider> _providers = [];
    private IServiceProvider _services = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Creates a database with an Administrator, "alice", who uses two-factor authentication.
    /// </summary>
    /// <returns>A task that completes when the account exists.</returns>
    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync(Ct);
        _services = WithNewKeys();
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AdminDbContext>().Database.MigrateAsync(Ct);
        await scope.ServiceProvider.GetRequiredService<UserAdminService>().EnsureRolesAsync();

        var users = Users(scope);
        var alice = new AdminUser { UserName = "alice", DisplayName = "Alice Example" };
        Assert.True((await users.CreateAsync(alice, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(alice, Roles.Administrator)).Succeeded);
        Assert.True((await users.ResetAuthenticatorKeyAsync(alice)).Succeeded);
        Assert.True((await users.SetTwoFactorEnabledAsync(alice, true)).Succeeded);
    }

    /// <summary>
    /// Closes the database.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }

        await _connection.DisposeAsync();
    }

    /// <summary>
    /// The database never holds the authenticator key or a recovery code as text.
    /// </summary>
    [Fact]
    public async Task Secrets_are_encrypted_in_the_database()
    {
        await using var scope = _services.CreateAsyncScope();
        var alice = await AliceAsync(scope);
        var key = await Users(scope).GetAuthenticatorKeyAsync(alice);
        var codes = (await Users(scope).GenerateNewTwoFactorRecoveryCodesAsync(alice, 10))!.ToList();

        var stored = await StoredAsync();

        Assert.Equal(2, stored.Count);
        Assert.All(stored, value => Assert.DoesNotContain(key!, value));
        Assert.All(codes, code => Assert.All(stored, value => Assert.DoesNotContain(code, value)));
    }

    /// <summary>
    /// A recovery code works once, however it is typed.
    /// </summary>
    [Fact]
    public async Task A_recovery_code_works_once()
    {
        await using var scope = _services.CreateAsyncScope();
        var users = Users(scope);
        var alice = await AliceAsync(scope);
        var code = (await users.GenerateNewTwoFactorRecoveryCodesAsync(alice, 10))!.First();
        var typed = TwoFactorCodes.CleanRecoveryCode($" {code.ToLowerInvariant().Replace("-", " ")} ");

        Assert.Equal(code, typed);
        Assert.True((await users.RedeemTwoFactorRecoveryCodeAsync(alice, typed)).Succeeded);
        Assert.False((await users.RedeemTwoFactorRecoveryCodeAsync(alice, typed)).Succeeded);
        Assert.Equal(9, await users.CountRecoveryCodesAsync(alice));
    }

    /// <summary>
    /// After a restore without "dp-keys", sign-in must still ask for a code. Identity skips the second step when it finds no key.
    /// </summary>
    [Fact]
    public async Task An_unreadable_key_does_not_turn_the_second_step_off()
    {
        await using var scope = WithNewKeys().CreateAsyncScope();
        var users = Users(scope);
        var alice = await AliceAsync(scope);

        Assert.True(await users.GetTwoFactorEnabledAsync(alice));
        Assert.Contains(users.Options.Tokens.AuthenticatorTokenProvider, await users.GetValidTwoFactorProvidersAsync(alice));
        Assert.Equal(0, await users.CountRecoveryCodesAsync(alice));
    }

    /// <summary>
    /// "--reset-admin" lets a locked-out Administrator in again, also when the keys that encrypted the secrets are gone.
    /// </summary>
    [Fact]
    public async Task Resetting_an_administrator_turns_it_off()
    {
        await using var scope = WithNewKeys().CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<UserAdminService>().ResetAdministratorAsync("alice", "another long password");

        Assert.False((await AliceAsync(scope)).TwoFactorEnabled);
        Assert.Empty(await StoredAsync());
    }

    /// <summary>
    /// An Administrator can turn it off for someone else, which signs that user out. Their own takes their password, on the profile page.
    /// </summary>
    [Fact]
    public async Task Administrators_can_turn_it_off_for_others_only()
    {
        await using var scope = _services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<UserAdminService>();
        var alice = await AliceAsync(scope);
        var stamp = alice.SecurityStamp;

        SignIn(scope, alice.Id, Roles.Administrator);
        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.TurnOffTwoFactorAsync(alice.Id));
        SignIn(scope, "someone-else", Roles.Issuer);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.TurnOffTwoFactorAsync(alice.Id));
        SignIn(scope, "someone-else", Roles.Administrator);
        await admin.TurnOffTwoFactorAsync(alice.Id);

        await using var after = _services.CreateAsyncScope();
        var changed = await AliceAsync(after);
        Assert.False(changed.TwoFactorEnabled);
        Assert.NotEqual(stamp, changed.SecurityStamp);
    }

    /// <summary>
    /// The cookie carries the display name, for the user menu.
    /// </summary>
    [Fact]
    public async Task The_display_name_is_a_claim()
    {
        await using var scope = _services.CreateAsyncScope();

        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<AdminUser>>().CreateAsync(await AliceAsync(scope));

        Assert.Equal("Alice Example", principal.FindFirstValue(AdminClaimsFactory.DisplayName));
        Assert.True(principal.IsInRole(Roles.Administrator));
    }

    /// <summary>
    /// The QR code's address follows the format that authenticator apps read.
    /// </summary>
    [Fact]
    public void The_qr_code_names_the_app_and_the_user()
    {
        Assert.Equal("otpauth://totp/EntitleForge:alice%40example.com?secret=ABCD2345&issuer=EntitleForge&digits=6",
            TwoFactorCodes.CreateUri("alice@example.com", "ABCD2345"));
        Assert.Equal("123456", TwoFactorCodes.CleanCode(" 123 456 "));
    }

    private static UserManager<AdminUser> Users(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();

    private static async Task<AdminUser> AliceAsync(IServiceScope scope) => (await Users(scope).FindByNameAsync("alice"))!;

    private static void SignIn(IServiceScope scope, string id, string role)
    {
        var identity = new ClaimsIdentity([new(ClaimTypes.NameIdentifier, id), new(ClaimTypes.Name, "tester"), new(ClaimTypes.Role, role)], "test");
        ((IHostEnvironmentAuthenticationStateProvider)scope.ServiceProvider.GetRequiredService<AuthenticationStateProvider>())
            .SetAuthenticationState(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity))));
    }

    private async Task<List<string?>> StoredAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AdminDbContext>().UserTokens.AsNoTracking().Select(t => t.Value).ToListAsync(Ct);
    }

    private ServiceProvider WithNewKeys()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>()
            .AddDbContextFactory<AdminDbContext>(o => o.UseSqlite(_connection))
            .AddSingleton(s => new SetupCode(Path.GetTempPath(), s.GetRequiredService<ILogger<SetupCode>>()))
            .AddAdminIdentity()
            .BuildServiceProvider();
        _providers.Add(services);
        return services;
    }
}
