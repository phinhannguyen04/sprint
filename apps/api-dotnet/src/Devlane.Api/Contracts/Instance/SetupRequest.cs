namespace Devlane.Api.Contracts.Instance;

public sealed record SetupRequest(string? FirstName, string? LastName, string? Email, string? Password, string? CompanyName);
