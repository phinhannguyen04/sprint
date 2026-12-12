namespace Devlane.Domain.Instance;

public sealed class InstanceAdminRow
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int Role { get; set; }
    public bool IsVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UserEmail { get; set; }
    public string? UserDisplayName { get; set; }

    /// <summary>Go json shape: user_email / user_display_name are omitempty.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["user_id"] = UserId,
            ["role"] = Role,
            ["is_verified"] = IsVerified,
            ["created_at"] = CreatedAt,
            ["updated_at"] = UpdatedAt,
        };
        if (UserEmail is not null)
        {
            d["user_email"] = UserEmail;
        }
        if (!string.IsNullOrEmpty(UserDisplayName))
        {
            d["user_display_name"] = UserDisplayName;
        }
        return d;
    }
}
