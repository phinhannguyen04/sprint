namespace Devlane.Api.Contracts.Instance;

public sealed record TestEmailRequest(string? Host, string? Port, string? SenderEmail, string? Security, string? Username, string? Password);
