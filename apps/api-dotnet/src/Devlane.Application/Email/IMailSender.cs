namespace Devlane.Application.Email;

public interface IMailSender
{
    /// <summary>Send using the configured provider; throws when not configured or on failure.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
    /// <summary>Send with explicit settings (e.g. "test email" in admin UI) without persisting them.</summary>
    Task SendWithSettingsAsync(SmtpSettings cfg, string to, string subject, string body, CancellationToken ct = default);
}
