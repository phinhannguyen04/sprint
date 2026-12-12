using System.Text.Json.Serialization;

namespace Devlane.Application.Realtime;

/// <summary>Pushed to a user's open SSE streams. Type is "notification", "chat" or "poker".</summary>
public sealed record RealtimeEvent(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("workspace_id")] Guid WorkspaceId,
    [property: JsonPropertyName("peer_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? PeerId = null,
    [property: JsonPropertyName("issue_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? IssueId = null);
