using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations;

/// <summary>Dữ liệu trả về của cấu hình đồng bộ GitHub.</summary>
public sealed record GithubRepositorySyncResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("repository_id")]
    public Guid RepositoryId { get; init; }

    [JsonPropertyName("actor_id")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("workspace_integration_id")]
    public Guid WorkspaceIntegrationId { get; init; }

    [JsonPropertyName("label_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? LabelId { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("auto_link")]
    public bool AutoLink { get; init; }

    [JsonPropertyName("auto_close_on_merge")]
    public bool AutoCloseOnMerge { get; init; }

    [JsonPropertyName("in_progress_state_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? InProgressStateId { get; init; }

    [JsonPropertyName("done_state_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? DoneStateId { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("created_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CreatedById { get; init; }

    [JsonPropertyName("updated_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? UpdatedById { get; init; }
}
