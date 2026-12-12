using System.Text.Json.Nodes;

namespace Devlane.Api.Features.Projects;

public static class Network
{
    public const short Secret = 0, Public = 2;
}

internal static class J
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static void Put(Dictionary<string, object?> d, string key, string? v) { if (!string.IsNullOrEmpty(v)) d[key] = v; }
    public static void Put(Dictionary<string, object?> d, string key, Guid? v) { if (v is not null) d[key] = v; }
}

/// <summary>Port of model.Project. Soft-deleted rows are never loaded (deleted_at IS NULL filter in the store).</summary>
public sealed class Project
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Identifier { get; set; }
    public string? Slug { get; set; }
    public short Network { get; set; } = Features.Projects.Network.Public;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? DefaultAssigneeId { get; set; }
    public Guid? ProjectLeadId { get; set; }
    public Guid? UpdatedById { get; set; }
    public Guid? DefaultStateId { get; set; }
    public string? Emoji { get; set; }
    /// <summary>Raw JSON text of icon_prop ("{}" when empty).</summary>
    public string? IconProp { get; set; }
    public bool ModuleView { get; set; } = true;
    public bool CycleView { get; set; } = true;
    public bool IssueViewsView { get; set; } = true;
    public bool PageView { get; set; } = true;
    public bool IntakeView { get; set; } = true;
    public bool IsTimeTrackingEnabled { get; set; }
    public bool GuestViewAllFeatures { get; set; }
    public string? CoverImage { get; set; }
    public string Timezone { get; set; } = "UTC";
    public int ArchiveIn { get; set; }
    public int CloseIn { get; set; }
    public DateTime? ArchivedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["workspace_id"] = WorkspaceId, ["name"] = Name };
        J.Put(d, "description", Description);
        J.Put(d, "identifier", Identifier);
        J.Put(d, "slug", Slug);
        d["network"] = Network;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        J.Put(d, "created_by_id", CreatedById);
        J.Put(d, "default_assignee_id", DefaultAssigneeId);
        J.Put(d, "project_lead_id", ProjectLeadId);
        J.Put(d, "updated_by_id", UpdatedById);
        J.Put(d, "default_state_id", DefaultStateId);
        J.Put(d, "emoji", Emoji);
        if (!string.IsNullOrWhiteSpace(IconProp) && JsonNode.Parse(IconProp) is JsonObject o && o.Count > 0) d["icon_prop"] = o;
        d["module_view"] = ModuleView;
        d["cycle_view"] = CycleView;
        d["issue_views_view"] = IssueViewsView;
        d["page_view"] = PageView;
        d["intake_view"] = IntakeView;
        d["is_time_tracking_enabled"] = IsTimeTrackingEnabled;
        d["guest_view_all_features"] = GuestViewAllFeatures;
        J.Put(d, "cover_image", CoverImage);
        d["timezone"] = Timezone;
        d["archive_in"] = ArchiveIn;
        d["close_in"] = CloseIn;
        if (ArchivedAt is not null) d["archived_at"] = J.U(ArchivedAt.Value);
        return d;
    }
}

public sealed class ProjectMember
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? MemberId { get; set; }
    public short Role { get; set; } = 10;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson() => new()
    {
        ["id"] = Id, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId, ["member_id"] = MemberId, ["role"] = Role,
        ["created_at"] = J.U(CreatedAt), ["updated_at"] = J.U(UpdatedAt),
    };
}

public sealed class ProjectInvite
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Email { get; set; } = "";
    public bool Accepted { get; set; }
    public string Token { get; set; } = "";
    public string? Message { get; set; }
    public DateTime? RespondedAt { get; set; }
    public short Role { get; set; } = 10;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId, ["email"] = Email, ["accepted"] = Accepted, ["token"] = Token,
        };
        J.Put(d, "message", Message);
        if (RespondedAt is not null) d["responded_at"] = J.U(RespondedAt.Value);
        d["role"] = Role;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        J.Put(d, "created_by_id", CreatedById);
        J.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

/// <summary>Port of model.State (table "states"; Oracle columns "group" and "default" are quoted reserved words).</summary>
public sealed class ProjectState
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Color { get; set; } = "";
    public string? Slug { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public double Sequence { get; set; } = 65535;
    public string? Group { get; set; } = "backlog";
    public bool Default { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        J.Put(d, "description", Description);
        d["color"] = Color;
        J.Put(d, "slug", Slug);
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        d["sequence"] = Sequence;
        d["group"] = Group ?? "";
        d["default"] = Default;
        return d;
    }
}

public sealed class ProjectLabel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ParentId { get; set; }
    public string? Color { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        J.Put(d, "description", Description);
        J.Put(d, "project_id", ProjectId);
        d["workspace_id"] = WorkspaceId;
        J.Put(d, "parent_id", ParentId);
        J.Put(d, "color", Color);
        d["sort_order"] = SortOrder;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        return d;
    }
}

public sealed class UserFavorite
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid EntityIdentifier { get; set; }
    public bool IsFolder { get; set; }
    public Guid? ParentId { get; set; }
    public double SortOrder { get; set; } = 65535;
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["name"] = Name, ["type"] = Type, ["entity_type"] = EntityType, ["entity_identifier"] = EntityIdentifier,
            ["is_folder"] = IsFolder,
        };
        J.Put(d, "parent_id", ParentId);
        d["sort_order"] = SortOrder;
        d["workspace_id"] = WorkspaceId;
        J.Put(d, "project_id", ProjectId);
        d["user_id"] = UserId;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        J.Put(d, "created_by_id", CreatedById);
        J.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
