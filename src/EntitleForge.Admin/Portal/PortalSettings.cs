using System.Net.Mail;

using EntitleForge.Admin.Settings;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// How the customer portal works, which Administrators change on the settings page. Its looks are in <see cref="PortalBranding"/>.
/// </summary>
public sealed record PortalSettings : ISettingsSection
{
    /// <inheritdoc />
    public static string SectionName => "Portal";

    /// <summary>
    /// Whether the customer portal is available at all.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Shown in the portal's header and in emails.
    /// </summary>
    public string Title { get; set; } = "Customer Portal";

    /// <summary>
    /// The address customers use, e.g. "https://licensing.example.com". Used for the link in sign-in emails.
    /// Without it, those emails contain only the code.
    /// </summary>
    public string? PublicUrl { get; set; }

    /// <summary>
    /// Refuse the portal over plain HTTP, except from this machine.
    /// </summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>
    /// Optional address shown to customers who need help.
    /// </summary>
    public string? SupportEmail { get; set; }

    /// <summary>
    /// How long an emailed sign-in code works, in minutes.
    /// </summary>
    public int CodeLifetimeMinutes { get; set; } = 15;

    /// <summary>
    /// The most sign-in codes sent to one address in an hour.
    /// </summary>
    public int MaxCodesPerEmailPerHour { get; set; } = 5;

    /// <summary>
    /// How many times a code may be typed, right or wrong, before it stops working.
    /// </summary>
    public int MaxAttemptsPerCode { get; set; } = 5;

    /// <summary>
    /// How long a customer stays signed in, in hours.
    /// </summary>
    public int SessionHours { get; set; } = 8;

    /// <summary>
    /// Sign-in form posts allowed per source address per minute.
    /// </summary>
    public int SignInPostsPerMinute { get; set; } = 10;

    /// <summary>
    /// How many times a customer may move a license to another machine themselves, after registering the first one.
    /// Staff can always change it, and can give the allowance back, on the license's page.
    /// </summary>
    public int MachineChangesAllowed { get; set; } = 2;

    /// <summary>
    /// Portal activity (sign-ins, downloads, machine changes) older than this is deleted. 0 keeps everything.
    /// </summary>
    public int ActivityRetentionDays { get; set; } = 365;

    /// <summary>
    /// Removes spaces around the text values, and the slash at the end of the address. Empty optional values become null.
    /// </summary>
    /// <returns>The tidied values.</returns>
    public PortalSettings Normalize() => this with
    {
        Title = (Title ?? "").Trim(),
        PublicUrl = string.IsNullOrWhiteSpace(PublicUrl) ? null : PublicUrl.Trim().TrimEnd('/'),
        SupportEmail = string.IsNullOrWhiteSpace(SupportEmail) ? null : SupportEmail.Trim(),
    };

    /// <summary>
    /// Checks the values, from <see cref="Normalize"/>.
    /// </summary>
    /// <exception cref="ArgumentException">A value is wrong. The message is for the user.</exception>
    public void Validate()
    {
        // The title is part of an email's subject, which can't have line breaks.
        if (Title.Length is 0 or > 100 || Title.Any(char.IsControl))
        {
            throw new ArgumentException("Enter a title of up to 100 characters.");
        }

        ValidatePublicUrl();

        if (SupportEmail is not null
            && !(MailAddress.TryCreate(SupportEmail, out var address) && address.Address == SupportEmail && address.DisplayName.Length == 0))
        {
            throw new ArgumentException("Enter the support address as a plain email address, such as support@example.com.");
        }

        Check("Code lifetime", CodeLifetimeMinutes, 1, 60);
        Check("Codes per hour", MaxCodesPerEmailPerHour, 1, 100);
        Check("Attempts per code", MaxAttemptsPerCode, 1, 10);
        Check("Session length", SessionHours, 1, 720);
        Check("Sign-in attempts per minute", SignInPostsPerMinute, 1, 1000);
        Check("Machine changes", MachineChangesAllowed, 0, 100);
        Check("Days to keep activity", ActivityRetentionDays, 0, 3650);
    }

    private void ValidatePublicUrl()
    {
        if (PublicUrl is null)
        {
            return;
        }

        if (!Uri.TryCreate(PublicUrl, UriKind.Absolute, out var url) || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
            || url.UserInfo.Length > 0 || PublicUrl.AsSpan().ContainsAny('?', '#') || PublicUrl.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("Enter the public address in full, such as https://licensing.example.com.");
        }

        if (url.AbsolutePath.EndsWith("/portal", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Enter the public address without /portal at the end. It is added to the links.");
        }

        if (RequireHttps && url.Scheme != Uri.UriSchemeHttps && !url.IsLoopback)
        {
            throw new ArgumentException("The public address must start with https:// while the portal requires HTTPS.");
        }
    }

    private static void Check(string name, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            throw new ArgumentException($"{name} must be from {min} to {max}.");
        }
    }
}
