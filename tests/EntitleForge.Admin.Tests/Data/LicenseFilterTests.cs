using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Tests.Fakes;
using EntitleForge.Admin.Utils;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Data;

/// <summary>
/// Tests for the license groups of the dashboard and the license list, and for the words that say when a license expires.
/// </summary>
public class LicenseFilterTests
{
    private static readonly DateTime Now = new(2027, 3, 10, 15, 0, 0, DateTimeKind.Utc);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Each group has the right licenses, both in the database and in memory.
    /// </summary>
    /// <param name="filter">The group.</param>
    /// <param name="expected">The licenses in it.</param>
    [Theory]
    [InlineData(LicenseFilter.Active, "awaiting,forever,later,soon")]
    [InlineData(LicenseFilter.Expiring, "soon")]
    [InlineData(LicenseFilter.Awaiting, "awaiting")]
    [InlineData(LicenseFilter.Expired, "expired,expired-awaiting")]
    [InlineData(LicenseFilter.Revoked, "revoked")]
    public async Task Groups_are_the_same_in_the_database_and_in_memory(LicenseFilter filter, string expected)
    {
        await using var database = await SettingsDatabase.CreateAsync();
        await using var db = await database.Services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync(Ct);
        var product = new Product { Id = 1, Name = "Acme Ops", Code = "acme-ops" };
        var customer = new Customer { Name = "Customer" };
        IssuedLicense License(string name, int? days = null, bool registers = false, string? machine = null, bool revoked = false) => new()
        {
            Id = Guid.NewGuid(), Product = product, Customer = customer, Notes = name, ExpiresUtc = days is { } d ? Now.AddDays(d) : null,
            CustomerRegistersMachine = registers, MachineId = machine, RevokedUtc = revoked ? Now.AddDays(-1) : null,
        };
        db.Licenses.AddRange(
            License("forever", registers: true, machine: "AAAA"), License("later", 31), License("soon", 30), License("expired", 0),
            License("awaiting", registers: true), License("expired-awaiting", -1, registers: true), License("revoked", 5, registers: true, revoked: true));
        await db.SaveChangesAsync(Ct);

        var stored = await db.Licenses.AsNoTracking().WithStatus(filter, Now).Select(l => l.Notes!).ToListAsync(Ct);
        var loaded = (await db.Licenses.AsNoTracking().ToListAsync(Ct)).AsQueryable().WithStatus(filter, Now).Select(l => l.Notes!);

        Assert.Equal(expected, string.Join(',', stored.Order(StringComparer.Ordinal)));
        Assert.Equal(expected, string.Join(',', loaded.Order(StringComparer.Ordinal)));
    }

    /// <summary>
    /// Only near dates get words, counted in calendar days.
    /// </summary>
    /// <param name="hours">Hours until the license expires.</param>
    /// <param name="expected">The words.</param>
    [Theory]
    [InlineData(-1, null)]
    [InlineData(0, null)]
    [InlineData(8, "today")]
    [InlineData(10, "tomorrow")]
    [InlineData(24 * 12, "in 12 days")]
    [InlineData(24 * 30, "in 30 days")]
    [InlineData(24 * 31, null)]
    public void Near_dates_are_put_in_words(int hours, string? expected) => Assert.Equal(expected, ExpiryText.IfSoon(Now.AddHours(hours), Now));

    /// <summary>
    /// A license that never expires isn't expiring soon.
    /// </summary>
    [Fact]
    public void Never_is_not_soon() => Assert.Null(ExpiryText.IfSoon(null, Now));
}
