---
title: Minimal API
description: An API where some endpoints, and the service behind them, need a licensed feature.
---

An API where some endpoints need a licensed feature. Both the endpoints and the service behind them are protected.

## Program.cs

```csharp
using AcmeOps.Licensing;
using AcmeOps.Reports;
using EntitleForge.AspNetCore;
using EntitleForge.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
builder.Services.AddSingleton<ReportService>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<FeatureNotLicensedHandler>();

var app = builder.Build();

app.UseExceptionHandler();

var reports = app.MapGroup("/api/reports").RequireFeature(Feature.Reports);
reports.MapGet("/", (ReportService service) => service.List());
reports.MapGet("/trends", () => "Trends").RequireFeature(Feature.Analytics);

app.Run();
```

Without a license, `GET /api/reports/` answers with status 403:

```json
{
  "title": "Feature not licensed",
  "status": 403,
  "detail": "'Reports' requires an activated license."
}
```

## ReportService.cs

The service checks too, so it stays protected when something else calls it, such as a background job:

```csharp
using AcmeOps.Licensing;
using EntitleForge.Hosting;

namespace AcmeOps.Reports;

/// <summary>
/// Creates reports. Needs a license that includes <see cref="Feature.Reports"/>.
/// </summary>
/// <param name="license">The app's license state.</param>
public sealed class ReportService(LicenseService license)
{
    /// <summary>
    /// Lists the available reports.
    /// </summary>
    /// <returns>The report names.</returns>
    /// <exception cref="FeatureNotLicensedException">The Reports feature is not licensed.</exception>
    public IReadOnlyList<string> List()
    {
        license.EnsureEnabled(Feature.Reports);
        return ["Sales", "Stock"];
    }
}
```

## FeatureNotLicensedHandler.cs

Without this, the service's exception would become a 500. With it, the caller gets a 403:

```csharp
using EntitleForge.Hosting;
using Microsoft.AspNetCore.Diagnostics;

namespace AcmeOps.Reports;

/// <summary>
/// Turns a <see cref="FeatureNotLicensedException"/> into a 403 response.
/// </summary>
/// <param name="problemDetails">Writes the response body.</param>
public sealed class FeatureNotLicensedHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    /// <summary>
    /// Handles the exception when it is a licensing one.
    /// </summary>
    /// <param name="context">The current request.</param>
    /// <param name="exception">The exception that was thrown.</param>
    /// <param name="cancellationToken">Cancels the response.</param>
    /// <returns>True when the exception was handled.</returns>
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not FeatureNotLicensedException)
        {
            return false;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = StatusCodes.Status403Forbidden, Title = "Feature not licensed", Detail = exception.Message },
        });
    }
}
```

> [!NOTE]
> `RequireFeature` checks the license, not the caller. Add `RequireAuthorization()` as well when an endpoint isn't public.
