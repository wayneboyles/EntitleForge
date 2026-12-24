namespace EntitleForge.Admin.Portal;

/// <summary>
/// A sign-in request waiting for the background sender. See <see cref="PortalSignInService.ProcessAsync"/>.
/// </summary>
/// <param name="Email">The normalized address to send a code to.</param>
/// <param name="From">The address the request came from, for the log.</param>
/// <param name="BaseUrl">The portal's address, for the sign-in link.</param>
public sealed record PortalSignInRequest(string Email, string? From, string BaseUrl);
