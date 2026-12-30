using System.Buffers.Text;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Settings;

using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// Passwordless sign-in for customers: a one-time code, or link, sent to the email address on their licenses.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="email">Sends the sign-in emails.</param>
/// <param name="time">The clock.</param>
/// <param name="activity">Records portal activity.</param>
/// <param name="settings">Has the portal settings, and the color of the button in the emails.</param>
/// <param name="logger">The logger.</param>
public sealed class PortalSignInService(
    IDbContextFactory<AdminDbContext> dbFactory, IEmailSender email, TimeProvider time,
    PortalActivityLog activity, SettingsStore settings, ILogger<PortalSignInService> logger)
{
    /// <summary>
    /// Normalizes an email address as typed by a customer.
    /// </summary>
    /// <param name="input">The address as typed.</param>
    /// <returns>The trimmed, lower-cased address, or null when it isn't a plain email address.</returns>
    public static string? NormalizeEmail(string? input)
    {
        var trimmed = input?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 200)
        {
            return null;
        }

        return MailAddress.TryCreate(trimmed, out var parsed) && parsed.Address == trimmed && parsed.DisplayName.Length == 0 ? trimmed : null;
    }

    /// <summary>
    /// Finds the licenses whose customer has this address (case doesn't matter).
    /// </summary>
    /// <param name="db">The database context to query.</param>
    /// <param name="normalizedEmail">The address, from <see cref="NormalizeEmail"/>.</param>
    /// <returns>The licenses, as a query.</returns>
    public static IQueryable<IssuedLicense> LicensesFor(AdminDbContext db, string normalizedEmail) =>
        db.Licenses.Where(l => l.Customer.Email != null && l.Customer.Email.Trim().ToLower() == normalizedEmail);

    /// <summary>
    /// Creates the principal for a signed-in customer.
    /// </summary>
    /// <param name="normalizedEmail">The customer's address, from <see cref="NormalizeEmail"/>.</param>
    /// <returns>The principal, for the portal's cookie scheme.</returns>
    public static ClaimsPrincipal CreatePrincipal(string normalizedEmail) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, normalizedEmail), new Claim(PortalDefaults.EmailClaim, normalizedEmail)], PortalDefaults.Scheme));

    /// <summary>
    /// Signs a customer in to the portal, for as long as the settings say.
    /// </summary>
    /// <param name="http">The request.</param>
    /// <param name="normalizedEmail">The customer's address, from <see cref="NormalizeEmail"/>.</param>
    /// <returns>A task that completes when the cookie is added to the response.</returns>
    public async Task SignInAsync(HttpContext http, string normalizedEmail)
    {
        var portal = (await settings.GetAsync<PortalSettings>(http.RequestAborted)).Value;
        await http.SignInAsync(PortalDefaults.Scheme, CreatePrincipal(normalizedEmail),
            new AuthenticationProperties { ExpiresUtc = time.GetUtcNow().AddHours(portal.SessionHours) });
    }

    /// <summary>
    /// Sends a code only when the address belongs to a customer with at least one license, and not more than
    /// <see cref="PortalSettings.MaxCodesPerEmailPerHour"/> times an hour. Otherwise nothing is sent.
    /// </summary>
    /// <param name="request">The queued sign-in request.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>A task that completes when the request has been handled.</returns>
    public async Task ProcessAsync(PortalSignInRequest request, CancellationToken ct)
    {
        var portal = (await settings.GetAsync<PortalSettings>(ct)).Value;
        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.PortalSignInCodes.Where(c => c.ExpiresUtc < now.AddDays(-1)).ExecuteDeleteAsync(ct);
        await activity.PruneAsync(portal.ActivityRetentionDays, ct);

        if (!await LicensesFor(db, request.Email).AnyAsync(ct))
        {
            // The address is deliberately not logged: logs shouldn't become a list of who tried which address.
            logger.LogInformation("Customer portal sign-in requested from {From} for an address with no licenses; no email sent", request.From);
            return;
        }

        var sentLastHour = await db.PortalSignInCodes.CountAsync(c => c.Email == request.Email && c.CreatedUtc > now.AddHours(-1), ct);
        if (sentLastHour >= portal.MaxCodesPerEmailPerHour)
        {
            logger.LogWarning("Customer portal sign-in for {Email} requested from {From}: hourly limit of {Limit} codes reached; no email sent",
                Mask(request.Email), request.From, portal.MaxCodesPerEmailPerHour);
            await activity.RecordAsync(PortalActivityKind.CodeLimitReached, request.Email, null,
                detail: $"{portal.MaxCodesPerEmailPerHour} codes in the last hour; no email sent", ipAddress: request.From, ct: ct);
            return;
        }

        // Only the newest code works.
        await db.PortalSignInCodes.Where(c => c.Email == request.Email && c.UsedUtc == null && c.ExpiresUtc > now)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresUtc, now), ct);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        db.PortalSignInCodes.Add(new PortalSignInCode
        {
            Email = request.Email, Salt = salt, CodeHash = Hash(salt + code), LinkTokenHash = Hash(token),
            CreatedUtc = now, ExpiresUtc = now.AddMinutes(portal.CodeLifetimeMinutes), RequestedFrom = request.From,
        });
        await db.SaveChangesAsync(ct);

        // The link only ever uses the configured address. The address of the request comes from the Host header, which the
        // sender chooses: a customer could be emailed a link that hands their sign-in to someone else's server.
        var link = string.IsNullOrWhiteSpace(portal.PublicUrl) ? null : $"{portal.PublicUrl.Trim().TrimEnd('/')}/portal/sign-in/link?token={token}";
        var branding = (await settings.GetAsync<PortalBranding>(ct)).Value;
        await email.SendAsync(BuildEmail(portal, request.Email, code, link, branding.ButtonColors()), ct);
        logger.LogInformation("Customer portal sign-in code sent to {Email} (requested from {From})", Mask(request.Email), request.From);
        await activity.RecordAsync(PortalActivityKind.CodeSent, request.Email, null, ipAddress: request.From, ct: ct);
    }

    /// <summary>
    /// Checks a typed code. Each code allows <see cref="PortalSettings.MaxAttemptsPerCode"/> tries in total.
    /// </summary>
    /// <param name="normalizedEmail">The address the code was sent to, from <see cref="NormalizeEmail"/>.</param>
    /// <param name="typed">The code as typed; anything but digits is ignored.</param>
    /// <param name="http">The request, recorded with a wrong code.</param>
    /// <param name="ct">Cancels the check.</param>
    /// <returns>True when the code is right; it is then used up.</returns>
    public async Task<bool> VerifyCodeAsync(string normalizedEmail, string? typed, HttpContext? http = null, CancellationToken ct = default)
    {
        var code = new string((typed ?? "").Where(char.IsAsciiDigit).ToArray());
        if (code.Length != 6)
        {
            return false;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.PortalSignInCodes.AsNoTracking()
            .Where(c => c.Email == normalizedEmail && c.UsedUtc == null && c.ExpiresUtc > now)
            .OrderByDescending(c => c.CreatedUtc).FirstOrDefaultAsync(ct);
        if (row is null)
        {
            return false;
        }

        // Take an attempt before comparing, in one atomic update, so parallel guesses can't exceed the limit.
        var max = (await settings.GetAsync<PortalSettings>(ct)).Value.MaxAttemptsPerCode;
        var reserved = await db.PortalSignInCodes
            .Where(c => c.Id == row.Id && c.UsedUtc == null && c.ExpiresUtc > now && c.Attempts < max)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Attempts, c => c.Attempts + 1), ct);
        if (reserved == 0)
        {
            return false;
        }

        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(row.Salt + code)), Encoding.ASCII.GetBytes(row.CodeHash)))
        {
            logger.LogWarning("Wrong customer portal sign-in code for {Email} (attempt {Attempt} of {Max})", Mask(normalizedEmail), row.Attempts + 1, max);
            // Only addresses with licenses get codes, so this records nothing about other addresses.
            await activity.RecordAsync(PortalActivityKind.WrongCode, normalizedEmail, http,
                detail: row.Attempts + 1 >= max ? $"Attempt {row.Attempts + 1} of {max}: the code no longer works" : $"Attempt {row.Attempts + 1} of {max}", ct: ct);
            return false;
        }
        return await ConsumeAsync(db, row.Id, now, ct);
    }

    /// <summary>
    /// Checks the token from an emailed link. A token works once.
    /// </summary>
    /// <param name="token">The token from the link.</param>
    /// <param name="ct">Cancels the check.</param>
    /// <returns>The address the link was sent to, or null.</returns>
    public async Task<string?> VerifyLinkAsync(string? token, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100)
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var hash = Hash(token);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.PortalSignInCodes.AsNoTracking()
            .SingleOrDefaultAsync(c => c.LinkTokenHash == hash && c.UsedUtc == null && c.ExpiresUtc > now, ct);
        return row is not null && await ConsumeAsync(db, row.Id, now, ct) ? row.Email : null;
    }

    /// <summary>
    /// Marks a code used. False if a parallel request already used it.
    /// </summary>
    private static async Task<bool> ConsumeAsync(AdminDbContext db, int id, DateTime now, CancellationToken ct) =>
        await db.PortalSignInCodes.Where(c => c.Id == id && c.UsedUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedUtc, now), ct) == 1;

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>
    /// "j***@contoso.com": enough to recognize in a log without writing the address out.
    /// </summary>
    private static string Mask(string address) => address.IndexOf('@') is > 0 and var at ? $"{address[0]}***{address[at..]}" : "***";

    private static EmailMessage BuildEmail(PortalSettings portal, string to, string code, string? link, (string Background, string Text) button)
    {
        var title = portal.Title;
        var minutes = portal.CodeLifetimeMinutes;
        var linkText = link is null ? "" : $" You can also sign in with this link:\n{link}";
        var text = $"""
            Your sign-in code for {title} is:

                {code}

            It expires in {minutes} minutes.{linkText}

            If you didn't ask to sign in, ignore this email. Nobody can sign in without the code.
            """;
        var h = HtmlEncoder.Default;
        var linkHtml = link is null
            ? ""
            : $"""<p><a href="{h.Encode(link)}" style="display:inline-block;background:{button.Background};color:{button.Text};padding:10px 18px;border-radius:4px;text-decoration:none">Sign in to see your licenses</a></p>""";
        var html = $"""
            <div style="font-family:-apple-system,Segoe UI,Roboto,Helvetica,Arial,sans-serif;font-size:15px;color:#1d273b;max-width:480px">
              <p>Your sign-in code for <strong>{h.Encode(title)}</strong> is:</p>
              <p style="font-size:30px;font-weight:700;letter-spacing:6px;font-family:Consolas,Menlo,monospace">{code}</p>
              <p>It expires in {minutes} minutes.</p>
              {linkHtml}
              <p style="color:#667382;font-size:13px">If you didn't ask to sign in, ignore this email. Nobody can sign in without the code.</p>
            </div>
            """;
        return new EmailMessage(to, $"Your sign-in code for {title}", text, html);
    }
}
