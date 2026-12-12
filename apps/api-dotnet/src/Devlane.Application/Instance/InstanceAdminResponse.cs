using System.Text.Json.Serialization;

namespace Devlane.Application.Instance;

/// <summary>Dữ liệu trả về của quản trị viên instance.</summary>
public sealed record InstanceAdminResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("user_id")]
    public Guid UserId { get; init; }

    [JsonPropertyName("role")]
    public int Role { get; init; }

    [JsonPropertyName("is_verified")]
    public bool IsVerified { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("user_email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UserEmail { get; init; }

    [JsonPropertyName("user_display_name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UserDisplayName { get; init; }
}
