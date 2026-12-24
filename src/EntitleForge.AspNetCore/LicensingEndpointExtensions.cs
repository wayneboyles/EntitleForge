using EntitleForge.Hosting;
using EntitleForge.Products;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.AspNetCore;

/// <summary>
/// Enforces licensed features on an app's minimal-API endpoints.
/// </summary>
public static class LicensingEndpointExtensions
{
    /// <summary>
    /// Returns 403 from a minimal-API endpoint when <paramref name="feature"/> is not licensed.
    /// Needs licensing registered with <see cref="LicensingServiceCollectionExtensions.AddLicensing"/>.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint builder type.</typeparam>
    /// <typeparam name="TFeature">The product's Feature enum.</typeparam>
    /// <param name="builder">The endpoint, or group of endpoints, to protect.</param>
    /// <param name="feature">The feature the endpoint requires; several combined means all of them.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder RequireFeature<TBuilder, TFeature>(this TBuilder builder, TFeature feature)
        where TBuilder : IEndpointConventionBuilder where TFeature : struct, Enum
    {
        var mask = FeatureMask.Of(feature);
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var license = context.HttpContext.RequestServices.GetRequiredService<LicenseService>();
            return license.IsEnabled(mask)
                ? await next(context)
                : Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Feature not licensed",
                    detail: $"'{license.Product.Describe(mask)}' requires an activated license.");
        });
    }
}