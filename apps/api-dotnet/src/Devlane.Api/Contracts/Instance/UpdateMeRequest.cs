namespace Devlane.Api.Contracts.Instance;

public sealed record UpdateMeRequest(string? FirstName, string? LastName, string? DisplayName, string? UserTimezone, string? Avatar, string? CoverImage);
