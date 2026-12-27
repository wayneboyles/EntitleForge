using System.Security.Claims;

using EntitleForge.Admin.Components.Pages.Settings;
using EntitleForge.Admin.Identity;

using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Identity;

/// <summary>
/// Tests for who can open the settings pages.
/// </summary>
public sealed class SettingsPolicyTests
{
    /// <summary>
    /// Only Administrators meet the policy.
    /// </summary>
    /// <param name="role">The user's role.</param>
    /// <param name="allowed">Whether the user gets in.</param>
    [Theory]
    [InlineData(Roles.Administrator, true)]
    [InlineData(Roles.Issuer, false)]
    [InlineData(Roles.Viewer, false)]
    public async Task Only_administrators_can_manage_settings(string role, bool allowed)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddAdminIdentity();
        await using var provider = services.BuildServiceProvider();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

        var result = await provider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(user, Policies.ManageSettings);

        Assert.Equal(allowed, result.Succeeded);
    }

    /// <summary>
    /// Every settings page requires the policy.
    /// </summary>
    /// <param name="page">The page.</param>
    [Theory]
    [InlineData(typeof(EmailSettingsPage))]
    [InlineData(typeof(StatusPage))]
    public void Settings_pages_require_the_policy(Type page) =>
        Assert.Contains(page.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true), a => ((AuthorizeAttribute)a).Policy == Policies.ManageSettings);
}
