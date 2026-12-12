namespace Devlane.Application.Common.Interfaces;

public interface ISmtpTester
{
    Task SendTestAsync(string host, int port, string security, string? username, string? password, string sender, string recipient, CancellationToken ct);
}
