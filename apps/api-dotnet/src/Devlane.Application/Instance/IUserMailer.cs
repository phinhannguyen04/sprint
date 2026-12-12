namespace Devlane.Application.Instance;

/// <summary>Sends account e-mails. Default is a no-op; the mail feature replaces it (register with AddSingleton to override).</summary>
public interface IUserMailer
{
    Task SendEmailChangeCodeAsync(string toEmail, string code, Guid userId, CancellationToken ct = default);
}
