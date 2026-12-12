namespace Devlane.Api.Contracts.Instance;

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
