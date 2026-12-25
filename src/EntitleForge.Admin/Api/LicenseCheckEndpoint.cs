using EntitleForge.Admin.Data;
using EntitleForge.Admin.Services;
using EntitleForge.Checks;
using EntitleForge.Hosting.Checks;
using EntitleForge.Machines;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Api;

/// <summary>
/// POST /api/v1/licenses/check: where installed apps confirm their license (products with online checks on).
/// Anonymous, because an app can't hold a secret, but the answer is signed with the product's own signing key,
/// so only this server can say "valid". The answer carries the app's nonce, so an old answer can't be replayed.
/// </summary>
public static class LicenseCheckEndpoint
{
    /// <summary>
    /// Maps POST /api/v1/licenses/check.
    /// </summary>
    /// <param name="endpoints">The app's endpoint routes.</param>
    /// <returns>The same endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapLicenseCheck(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/" + HttpLicenseCheckClient.Path, CheckAsync)
            .AllowAnonymous()
            .DisableAntiforgery()
            .RequireRateLimiting(LicenseApi.RateLimitPolicy)
            .WithTags("App license check")
            .WithSummary("Called by installed apps to confirm their license; the answer is signed with the product's signing key");
        return endpoints;
    }

    private static async Task<IResult> CheckAsync(LicenseCheckRequest? request, HttpContext http,
        IDbContextFactory<AdminDbContext> dbFactory, SigningKeyService keys, TimeProvider time, ILoggerFactory loggers)
    {
        if (request is null || request.LicenseId == Guid.Empty || string.IsNullOrWhiteSpace(request.Nonce) || request.Nonce.Length > 64
            || request.MachineId is { Length: > 32 })
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid license check request");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await db.Products.AnyAsync(p => p.Id == request.ProductId))
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Unknown product");
        }

        var license = await db.Licenses.AsNoTracking()
            .Where(l => l.Id == request.LicenseId && l.ProductId == request.ProductId)
            .Select(l => new { l.SigningKeyId, l.RevokedUtc, l.MachineId, l.Key })
            .FirstOrDefaultAsync();

        var verdict =
            license is null || license.Key.Length == 0 ? LicenseCheckVerdict.Unknown
            : license.RevokedUtc is not null ? LicenseCheckVerdict.Revoked
            : license.MachineId is not null && !SameMachine(license.MachineId, request.MachineId) ? LicenseCheckVerdict.Replaced
            : LicenseCheckVerdict.Valid;

        // Sign with the key that signed the license: the app is sure to trust that one. Otherwise the active key.
        byte? keyId = license?.SigningKeyId ?? (await keys.GetActiveAsync(request.ProductId))?.Id;
        if (keyId is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The product has no signing key");
        }

        var now = time.GetUtcNow();
        if (license is not null)
        {
            var ip = http.Connection.RemoteIpAddress?.ToString();
            var machine = request.MachineId;
            var verdictText = verdict.ToString();
            var utc = now.UtcDateTime;
            await db.Licenses.Where(l => l.Id == request.LicenseId).ExecuteUpdateAsync(u => u
                .SetProperty(l => l.LastCheckUtc, utc)
                .SetProperty(l => l.LastCheckIp, ip)
                .SetProperty(l => l.LastCheckMachineId, machine)
                .SetProperty(l => l.LastCheckVerdict, verdictText)
                .SetProperty(l => l.CheckCount, l => l.CheckCount + 1));
        }

        if (verdict != LicenseCheckVerdict.Valid)
        {
            loggers.CreateLogger(typeof(LicenseCheckEndpoint)).LogInformation(
                "License check for {LicenseId} (product {ProductId}) from {Ip}: {Verdict}", request.LicenseId, request.ProductId, http.Connection.RemoteIpAddress, verdict);
        }

        using var signer = await keys.LoadPrivateKeyAsync(request.ProductId, keyId.Value);
        var answer = new LicenseCheckAnswer(request.ProductId, request.LicenseId, verdict, request.Nonce, now, request.MachineId);
        http.Response.Headers.CacheControl = "no-store";
        return Results.Ok(LicenseCheckSigning.Sign(answer, keyId.Value, signer));
    }

    private static bool SameMachine(string registered, string? reported) =>
        MachineId.TryParse(registered, out var a) && MachineId.TryParse(reported, out var b) && a!.Equals(b);
}
