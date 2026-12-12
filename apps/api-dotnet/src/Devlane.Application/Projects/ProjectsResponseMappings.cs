using Devlane.Application.Common;
using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Chuyển entity của Projects thành dữ liệu trả về.</summary>
public static class ProjectsResponseMappings
{
    /// <summary>Dữ liệu trả về của project.</summary>
    public static ProjectResponse ToResponse(this Project e) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        Name = e.Name,
        Description = ResponseValues.Text(e.Description),
        Identifier = ResponseValues.Text(e.Identifier),
        Slug = ResponseValues.Text(e.Slug),
        Network = e.Network,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        DefaultAssigneeId = e.DefaultAssigneeId,
        ProjectLeadId = e.ProjectLeadId,
        UpdatedById = e.UpdatedById,
        DefaultStateId = e.DefaultStateId,
        Emoji = ResponseValues.Text(e.Emoji),
        IconProp = ResponseValues.FilledObject(e.IconProp),
        ModuleView = e.ModuleView,
        CycleView = e.CycleView,
        IssueViewsView = e.IssueViewsView,
        PageView = e.PageView,
        IntakeView = e.IntakeView,
        IsTimeTrackingEnabled = e.IsTimeTrackingEnabled,
        GuestViewAllFeatures = e.GuestViewAllFeatures,
        CoverImage = ResponseValues.Text(e.CoverImage),
        Timezone = e.Timezone,
        ArchiveIn = e.ArchiveIn,
        CloseIn = e.CloseIn,
        ArchivedAt = ResponseValues.Utc(e.ArchivedAt),
    };

    /// <summary>Dữ liệu trả về của lời mời vào project.</summary>
    public static ProjectInviteResponse ToResponse(this ProjectInvite e) => new()
    {
        Id = e.Id,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        Email = e.Email,
        Accepted = e.Accepted,
        Token = e.Token,
        Message = ResponseValues.Text(e.Message),
        RespondedAt = ResponseValues.Utc(e.RespondedAt),
        Role = e.Role,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của nhãn.</summary>
    public static ProjectLabelResponse ToResponse(this ProjectLabel e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = ResponseValues.Text(e.Description),
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        ParentId = e.ParentId,
        Color = ResponseValues.Text(e.Color),
        SortOrder = e.SortOrder,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };

    /// <summary>Dữ liệu trả về của thành viên project.</summary>
    public static ProjectMemberResponse ToResponse(this ProjectMember e) => new()
    {
        Id = e.Id,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        MemberId = e.MemberId,
        Role = e.Role,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };

    /// <summary>Dữ liệu trả về của state.</summary>
    public static ProjectStateResponse ToResponse(this ProjectState e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = ResponseValues.Text(e.Description),
        Color = e.Color,
        Slug = ResponseValues.Text(e.Slug),
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        Sequence = e.Sequence,
        Group = e.Group ?? "",
        Default = e.Default,
    };

    /// <summary>Dữ liệu trả về của mục yêu thích.</summary>
    public static UserFavoriteResponse ToResponse(this UserFavorite e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Type = e.Type,
        EntityType = e.EntityType,
        EntityIdentifier = e.EntityIdentifier,
        IsFolder = e.IsFolder,
        ParentId = e.ParentId,
        SortOrder = e.SortOrder,
        WorkspaceId = e.WorkspaceId,
        ProjectId = e.ProjectId,
        UserId = e.UserId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };
}
