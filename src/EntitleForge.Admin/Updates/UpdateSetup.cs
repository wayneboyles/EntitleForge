namespace EntitleForge.Admin.Updates;

/// <summary>
/// Sets up the daily check for a newer version.
/// </summary>
public static class UpdateSetup
{
    /// <summary>
    /// Adds <see cref="UpdateChecker"/> and its settings.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configuration">The app's settings.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddUpdateChecker(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<UpdateOptions>(configuration.GetSection("Updates"));
        services.AddHttpClient(nameof(UpdateChecker), client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.MaxResponseContentBufferSize = 1024 * 1024;
            // GitHub requires a name. It doesn't say which server or version is asking.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("EntitleForge");
        });
        services.AddSingleton<UpdateChecker>();
        services.AddHostedService(s => s.GetRequiredService<UpdateChecker>());
        return services;
    }
}
