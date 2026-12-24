namespace EntitleForge.Admin.Email;

/// <summary>
///     An email to send, with plain text and HTML bodies.
/// </summary>
/// <param name="To">The recipient's address.</param>
/// <param name="Subject">The subject line.</param>
/// <param name="TextBody">The plain text body.</param>
/// <param name="HtmlBody">The HTML body.</param>
public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);