namespace Devlane.Application.Email;

/// <summary>Supplies SMTP credentials.</summary>
public interface ISmtpSettingsProvider
{
    /// <summary>Null/empty Host means "not configured".</summary>
    Task<SmtpSettings?> GetAsync(CancellationToken ct = default);
}
