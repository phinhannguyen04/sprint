using Devlane.Application.Common;
using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Chuyển entity của Issues thành dữ liệu trả về.</summary>
public static class IssuesResponseMappings
{
    /// <summary>Dữ liệu trả về của phiên bản mô tả.</summary>
    public static DescriptionVersionResponse ToResponse(this DescriptionVersion e) => new()
    {
        Id = e.Id,
        IssueId = e.IssueId,
        DescriptionHtml = e.DescriptionHtml ?? "",
        CreatedById = e.CreatedById,
        OwnedById = e.OwnedById,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
    };

    /// <summary>Dữ liệu trả về của work item.</summary>
    public static IssueResponse ToResponse(this Issue e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        DescriptionHtml = ResponseValues.Text(e.DescriptionHtml),
        Priority = ResponseValues.Text(e.Priority),
        StartDate = ResponseValues.Utc(e.StartDate?.Date),
        TargetDate = ResponseValues.Utc(e.TargetDate?.Date),
        SequenceId = e.SequenceId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        StateId = e.StateId,
        ParentId = e.ParentId,
        AssigneeIds = e.AssigneeIds is { Count: > 0 } ? e.AssigneeIds : null,
        LabelIds = e.LabelIds is { Count: > 0 } ? e.LabelIds : null,
        CycleIds = e.CycleIds is { Count: > 0 } ? e.CycleIds : null,
        ModuleIds = e.ModuleIds is { Count: > 0 } ? e.ModuleIds : null,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        SortOrder = e.SortOrder,
        ArchivedAt = ResponseValues.Utc(e.ArchivedAt),
        IsDraft = e.IsDraft,
        IsEpic = e.IsEpic,
        Type = ResponseValues.Text(e.Type),
        EstimatePointId = e.EstimatePointId,
    };

    /// <summary>Dữ liệu trả về của hoạt động của work item.</summary>
    public static IssueActivityResponse ToResponse(this IssueActivity e) => new()
    {
        Id = e.Id,
        IssueId = e.IssueId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        Verb = e.Verb,
        Field = e.Field,
        OldValue = e.OldValue,
        NewValue = e.NewValue,
        Comment = e.CommentText,
        IssueCommentId = e.IssueCommentId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        ActorId = e.ActorId,
        OldIdentifier = e.OldIdentifier,
        NewIdentifier = e.NewIdentifier,
        Epoch = e.Epoch,
    };

    /// <summary>Dữ liệu trả về của bình luận.</summary>
    public static IssueCommentResponse ToResponse(this IssueComment e) => new()
    {
        Id = e.Id,
        IssueId = e.IssueId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        Comment = e.CommentText ?? "",
        Access = e.Access,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của liên kết của work item.</summary>
    public static IssueLinkResponse ToResponse(this IssueLink e) => new()
    {
        Id = e.Id,
        Title = e.Title,
        Url = e.Url,
        IssueId = e.IssueId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của reaction.</summary>
    public static ReactionResponse ToResponse(this Reaction e, string targetKey) => new()
    {
        Id = e.Id,
        IssueId = targetKey == "issue_id" ? e.TargetId : null,
        CommentId = targetKey == "comment_id" ? e.TargetId : null,
        Reaction = e.ReactionName,
        ActorId = e.ActorId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
    };

    /// <summary>Dữ liệu trả về của mục vừa xem.</summary>
    public static UserRecentVisitResponse ToResponse(this UserRecentVisit e, string? displayTitle = null, string? displayIdentifier = null) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        ProjectId = e.ProjectId,
        UserId = e.UserId,
        EntityIdentifier = e.EntityIdentifier,
        EntityName = e.EntityName,
        LastVisitedAt = ResponseValues.Utc(e.LastVisitedAt),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        DisplayTitle = ResponseValues.Text(displayTitle),
        DisplayIdentifier = ResponseValues.Text(displayIdentifier),
    };
}
