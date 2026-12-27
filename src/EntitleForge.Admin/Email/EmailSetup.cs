using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Utils;

using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Email;

/// <summary>
/// Sets up sending email.
/// </summary>
public static class EmailSetup
{
    /// <summary>
    /// Logged when the stored user name or password can't be decrypted.
    /// </summary>
    internal const string UnreadableMessage = "The SMTP user name or password can't be decrypted, so no email is sent. The database was probably restored "
        + "without its \"dp-keys\" folder. Enter them again under Settings, Email";

    // Where these settings were before they moved to the database.
    private static readonly string[] OldKeys =
        ["Email:From", "Email:FromName", "Email:Smtp:Host", "Email:Smtp:UserName", "Email:Smtp:Password"];

    /// <summary>
    /// Adds the email sender and the email settings. Needs <see cref="SettingsStore"/>.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configuration">The app's configuration, for "Email:PickupDirectory".</param>
    /// <param name="dataDir">The data folder, where the pickup folder is by default.</param>
    /// <param name="contentRoot">The folder a relative "Email:PickupDirectory" starts from.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration, string dataDir, string contentRoot)
    {
        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.PostConfigure<EmailOptions>(o => o.PickupDirectory = string.IsNullOrWhiteSpace(o.PickupDirectory)
            ? Path.Combine(dataDir, "mail-outbox")
            : PathUtils.Resolve(o.PickupDirectory, contentRoot));
        services.AddSingleton<EmailSettingsService>();
        services.AddSingleton<IEmailSender, EmailSender>();
        return services;
    }

    /// <summary>
    /// Warns at startup when emails are not sent, or when email settings are still in a file, where they have no effect.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>A task that completes when the settings are checked.</returns>
    public static async Task CheckEmailSettingsAsync(this WebApplication app)
    {
        // "licensing@localhost" was in the installers' sample settings, so it isn't something anyone chose.
        var ignored = OldKeys.Where(k => app.Configuration[k] is { Length: > 0 } v && v != new EmailSettings().From).ToList();
        if (ignored.Count > 0)
        {
            app.Logger.LogWarning("These settings are ignored: {Keys}. Email is now set up in the app, under Settings, Email. "
                + "Enter them there, then remove them from the settings file or the environment variables", string.Join(", ", ignored));
        }

        var current = await app.Services.GetRequiredService<SettingsStore>().GetAsync<EmailSettings>();
        if (!current.Value.SmtpEnabled)
        {
            app.Logger.LogWarning("SMTP is off: customer portal emails are written to {Folder} instead of sent. Turn it on under Settings, Email",
                app.Services.GetRequiredService<IOptions<EmailOptions>>().Value.PickupDirectory);
        }
        else if (current.Unreadable.Count > 0)
        {
            app.Logger.LogError(UnreadableMessage);
        }
    }
}
