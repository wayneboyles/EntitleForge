namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// The optional body of POST /api/v1/licenses/{id}/revoke.
/// </summary>
public sealed class RevokeApiRequest
{
    /// <summary>
    /// Why the license was revoked, such as "Refunded".
    /// </summary>
    public string? Reason { get; set; }
}
