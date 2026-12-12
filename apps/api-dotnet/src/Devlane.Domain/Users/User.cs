namespace Devlane.Domain.Users;

public sealed class User
{
    public Guid Id { get; set; }
    public string Password { get; set; } = "";
    public string Username { get; set; } = "";
    public string? Email { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? DisplayName { get; set; }
    public string? Avatar { get; set; }
    public string? CoverImage { get; set; }
    public bool IsActive { get; set; }
    public bool IsOnboarded { get; set; }
    public bool IsPasswordAutoset { get; set; }
    public string UserTimezone { get; set; } = "UTC";
    public DateTime DateJoined { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
