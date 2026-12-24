namespace EntitleForge.Admin.Portal;

/// <summary>
/// "Portal" settings.
/// </summary>
public sealed class PortalOptions
{
    /// <summary>
    /// Whether the customer portal is available at all.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Shown in the portal's header and in emails.
    /// </summary>
    public string Title { get; set; } = "Customer portal";

    /// <summary>
    /// The address customers use, e.g. "https://licensing.example.com". Used for the link in sign-in emails. Set it when
    /// the portal is reachable from outside; otherwise the address of the request is used.
    /// </summary>
    public string? PublicUrl { get; set; }

    /// <summary>
    /// A port that serves only the portal (and its style sheets), like Api:Port does for the API.
    /// </summary>
    public int? Port { get; set; }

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
    /// Portal activity (sign-ins, downloads, machine changes) older than this is deleted.
    /// </summary>
    public int ActivityRetentionDays { get; set; } = 365;
}
