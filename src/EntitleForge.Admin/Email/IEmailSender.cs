namespace EntitleForge.Admin.Email;

/// <summary>
///     Sends email, such as customer portal sign-in codes.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    ///     Sends a message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    /// <returns>A task that completes when the message has been handed over.</returns>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}