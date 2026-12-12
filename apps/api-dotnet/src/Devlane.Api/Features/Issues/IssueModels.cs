namespace Devlane.Api.Features.Issues;

/// <summary>Port of model.Issue (+ the derived id lists the service fills in).</summary>
public sealed class Issue
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? DescriptionHtml { get; set; }
    public string? Priority { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public int SequenceId { get; set; } = 1;
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? StateId { get; set; }
    public Guid? ParentId { get; set; }
    public List<Guid>? AssigneeIds { get; set; }
    public List<Guid>? LabelIds { get; set; }
    public List<Guid>? CycleIds { get; set; }
    public List<Guid>? ModuleIds { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime? ArchivedAt { get; set; }
    public bool IsDraft { get; set; }
    public bool IsEpic { get; set; }
    public string? Type { get; set; } = "task";
    public Guid? EstimatePointId { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        IJ.Put(d, "description_html", DescriptionHtml);
        IJ.Put(d, "priority", Priority);
        if (StartDate is not null) d["start_date"] = IJ.U(StartDate.Value.Date);
        if (TargetDate is not null) d["target_date"] = IJ.U(TargetDate.Value.Date);
        d["sequence_id"] = SequenceId;
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        IJ.Put(d, "state_id", StateId);
        IJ.Put(d, "parent_id", ParentId);
        if (AssigneeIds is { Count: > 0 }) d["assignee_ids"] = AssigneeIds;
        if (LabelIds is { Count: > 0 }) d["label_ids"] = LabelIds;
        if (CycleIds is { Count: > 0 }) d["cycle_ids"] = CycleIds;
        if (ModuleIds is { Count: > 0 }) d["module_ids"] = ModuleIds;
        d["created_at"] = IJ.U(CreatedAt);
        d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById);
        IJ.Put(d, "updated_by_id", UpdatedById);
        d["sort_order"] = SortOrder;
        IJ.PutTime(d, "archived_at", ArchivedAt);
        d["is_draft"] = IsDraft;
        d["is_epic"] = IsEpic;
        IJ.Put(d, "type", Type);
        IJ.Put(d, "estimate_point_id", EstimatePointId);
        return d;
    }
}

public sealed class IssueActivity
{
    public Guid Id { get; set; }
    public Guid? IssueId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Verb { get; set; } = "created";
    public string? Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? CommentText { get; set; }
    public Guid? IssueCommentId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public Guid? ActorId { get; set; }
    public Guid? OldIdentifier { get; set; }
    public Guid? NewIdentifier { get; set; }
    public double? Epoch { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id };
        IJ.Put(d, "issue_id", IssueId);
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["verb"] = Verb;
        if (Field is not null) d["field"] = Field;
        if (OldValue is not null) d["old_value"] = OldValue;
        if (NewValue is not null) d["new_value"] = NewValue;
        if (CommentText is not null) d["comment"] = CommentText;
        IJ.Put(d, "issue_comment_id", IssueCommentId);
        d["created_at"] = IJ.U(CreatedAt);
        d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById);
        IJ.Put(d, "updated_by_id", UpdatedById);
        IJ.Put(d, "actor_id", ActorId);
        IJ.Put(d, "old_identifier", OldIdentifier);
        IJ.Put(d, "new_identifier", NewIdentifier);
        if (Epoch is not null) d["epoch"] = Epoch;
        return d;
    }
}

public sealed class IssueComment
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? CommentText { get; set; }
    public string Access { get; set; } = "INTERNAL";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["issue_id"] = IssueId, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId,
            ["comment"] = CommentText ?? "", ["access"] = Access, ["created_at"] = IJ.U(CreatedAt), ["updated_at"] = IJ.U(UpdatedAt),
        };
        IJ.Put(d, "created_by_id", CreatedById);
        IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

/// <summary>issue_reactions / comment_reactions row. <see cref="TargetId"/> is issue_id or comment_id.</summary>
public sealed class Reaction
{
    public Guid Id { get; set; }
    public Guid TargetId { get; set; }
    public string ReactionName { get; set; } = "";
    public Guid ActorId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }

    public Dictionary<string, object?> ToJson(string targetKey) => new()
    {
        ["id"] = Id, [targetKey] = TargetId, ["reaction"] = ReactionName, ["actor_id"] = ActorId,
        ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId, ["created_at"] = IJ.U(CreatedAt),
    };
}

public sealed class IssueLink
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public Guid IssueId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["title"] = Title, ["url"] = Url, ["issue_id"] = IssueId, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId,
            ["created_at"] = IJ.U(CreatedAt), ["updated_at"] = IJ.U(UpdatedAt),
        };
        IJ.Put(d, "created_by_id", CreatedById);
        IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class IssueRelationRow
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public Guid RelatedIssueId { get; set; }
    public string RelationType { get; set; } = "relates_to";
}

public sealed class DescriptionVersion
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public string? DescriptionHtml { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? OwnedById { get; set; }
    public DateTime CreatedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["issue_id"] = IssueId, ["description_html"] = DescriptionHtml ?? "" };
        IJ.Put(d, "created_by_id", CreatedById);
        IJ.Put(d, "owned_by_id", OwnedById);
        d["created_at"] = IJ.U(CreatedAt);
        return d;
    }
}

public sealed class FileAsset
{
    public Guid Id { get; set; }
    public string Asset { get; set; } = "";
    public string? Attributes { get; set; }
    public double AssetSize { get; set; }
    public bool IsUploaded { get; set; }
    public Guid? IssueId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? WorkspaceId { get; set; }

    public string? Name()
    {
        if (string.IsNullOrWhiteSpace(Attributes)) return null;
        try
        {
            return System.Text.Json.Nodes.JsonNode.Parse(Attributes) is System.Text.Json.Nodes.JsonObject o && o["name"] is { } n ? n.GetValue<string>() : null;
        }
        catch { return null; }
    }
}

public sealed class IssueAttachment
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public Guid AssetId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
}

public sealed class UserRecentVisit
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid UserId { get; set; }
    public Guid? EntityIdentifier { get; set; }
    public string EntityName { get; set; } = "";
    public DateTime LastVisitedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson(string? displayTitle = null, string? displayIdentifier = null)
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["workspace_id"] = WorkspaceId };
        IJ.Put(d, "project_id", ProjectId);
        d["user_id"] = UserId;
        IJ.Put(d, "entity_identifier", EntityIdentifier);
        d["entity_name"] = EntityName;
        d["last_visited_at"] = IJ.U(LastVisitedAt);
        d["created_at"] = IJ.U(CreatedAt);
        d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById);
        IJ.Put(d, "updated_by_id", UpdatedById);
        IJ.Put(d, "display_title", displayTitle);
        IJ.Put(d, "display_identifier", displayIdentifier);
        return d;
    }
}
