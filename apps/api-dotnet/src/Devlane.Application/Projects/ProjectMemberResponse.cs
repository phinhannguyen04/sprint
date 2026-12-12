using System.Text.Json.Serialization;

namespace Devlane.Application.Projects;

/// <summary>Dữ liệu trả về của thành viên project.</summary>
public sealed record ProjectMemberResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("member_id")]
    public Guid? MemberId { get; init; }

    [JsonPropertyName("role")]
    public short Role { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }
}
