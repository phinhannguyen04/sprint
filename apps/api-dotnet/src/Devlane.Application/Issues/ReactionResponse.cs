using System.Text.Json.Serialization;

namespace Devlane.Application.Issues;

/// <summary>Dữ liệu trả về của reaction.</summary>
public sealed record ReactionResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("issue_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? IssueId { get; init; }

    [JsonPropertyName("comment_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CommentId { get; init; }

    [JsonPropertyName("reaction")]
    public string Reaction { get; init; } = null!;

    [JsonPropertyName("actor_id")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }
}
