namespace Devlane.Application.Common.Interfaces;

public interface ISmtpTester
{
    /// <summary>Gửi một email thử bằng thông số SMTP được truyền vào.</summary>
    Task SendTestAsync(string host, int port, string security, string? username, string? password, string sender, string recipient, CancellationToken ct);
}
