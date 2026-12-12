using System.Text.Json.Serialization;

namespace Devlane.Application.Workspaces;

/// <summary>Dữ liệu trả về của thành viên workspace.</summary>
public sealed record WorkspaceMemberResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("member_id")]
    public Guid MemberId { get; init; }

    [JsonPropertyName("role")]
    public short Role { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("member_display_name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MemberDisplayName { get; init; }

    [JsonPropertyName("member_email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MemberEmail { get; init; }

    [JsonPropertyName("member_avatar")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MemberAvatar { get; init; }
}
