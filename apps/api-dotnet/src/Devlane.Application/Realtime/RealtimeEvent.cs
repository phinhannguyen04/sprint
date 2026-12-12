namespace Devlane.Application.Realtime;

/// <summary>Pushed to a user's open SSE streams. Type is "notification", "chat" or "poker".</summary>
public sealed record RealtimeEvent(string Type, Guid WorkspaceId, Guid? PeerId = null, Guid? IssueId = null)
{
    /// <summary>Chuyển sự kiện realtime thành object JSON.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["type"] = Type, ["workspace_id"] = WorkspaceId.ToString() };
        if (PeerId is not null)
        {
            d["peer_id"] = PeerId.Value.ToString();
        }
        if (IssueId is not null)
        {
            d["issue_id"] = IssueId.Value.ToString();
        }
        return d;
    }
}
