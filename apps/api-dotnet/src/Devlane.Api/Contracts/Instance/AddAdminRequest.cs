namespace Devlane.Api.Contracts.Instance;

public sealed record AddAdminRequest(string? Email, int? Role);
