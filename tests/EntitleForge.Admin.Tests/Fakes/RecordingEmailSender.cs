using EntitleForge.Admin.Email;

namespace EntitleForge.Admin.Tests.Fakes;

/// <summary>
/// Keeps emails instead of sending them.
/// </summary>
internal sealed class RecordingEmailSender : IEmailSender
{
    /// <summary>
    /// The emails, oldest first.
    /// </summary>
    public List<EmailMessage> Sent { get; } = [];

    /// <summary>
    /// Keeps a message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Ignored.</param>
    /// <returns>A completed task.</returns>
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Sent.Add(message);
        return Task.CompletedTask;
    }
}
