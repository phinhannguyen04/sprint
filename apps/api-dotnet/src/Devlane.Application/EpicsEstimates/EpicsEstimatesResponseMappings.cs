using Devlane.Application.Common;
using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Chuyển entity của EpicsEstimates thành dữ liệu trả về.</summary>
public static class EpicsEstimatesResponseMappings
{
    /// <summary>Dữ liệu trả về của epic.</summary>
    public static EpicIssueResponse ToResponse(this EpicIssue e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = ResponseValues.FilledObject(e.Description),
        DescriptionHtml = ResponseValues.Text(e.DescriptionHtml),
        Priority = ResponseValues.Text(e.Priority),
        StartDate = ResponseValues.Utc(e.StartDate),
        TargetDate = ResponseValues.Utc(e.TargetDate),
        SequenceId = e.SequenceId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        StateId = e.StateId,
        ParentId = e.ParentId,
        AssigneeIds = e.AssigneeIds is { Count: > 0 } ? e.AssigneeIds : null,
        LabelIds = e.LabelIds is { Count: > 0 } ? e.LabelIds : null,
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

    /// <summary>Dữ liệu trả về của hệ ước lượng.</summary>
    public static EstimateResponse ToResponse(this Estimate e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = e.Description ?? "",
        Type = e.Type,
        LastUsed = e.LastUsed,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        Points = e.Points.Select(p => p.ToResponse()).ToList(),
    };

    /// <summary>Dữ liệu trả về của điểm ước lượng.</summary>
    public static EstimatePointResponse ToResponse(this EstimatePoint e) => new()
    {
        Id = e.Id,
        EstimateId = e.EstimateId,
        Key = e.PointKey,
        Description = e.Description ?? "",
        Value = e.PointValue,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của mục intake.</summary>
    public static IntakeIssueResponse ToResponse(this IntakeRow e) => new()
    {
        Id = e.Id,
        IntakeId = e.IntakeId,
        IssueId = e.IssueId,
        Status = e.Status,
        SnoozedTill = ResponseValues.Utc(e.SnoozedTill),
        DuplicateToId = e.DuplicateToId,
        Source = e.Source ?? "",
        SourceEmail = ResponseValues.Text(e.SourceEmail),
        ExternalSource = ResponseValues.Text(e.ExternalSource),
        ExternalId = ResponseValues.Text(e.ExternalId),
        Extra = ResponseValues.FilledObject(e.Extra),
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của vòng planning poker.</summary>
    public static PokerRoundResponse ToResponse(this PokerRound e) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        ProjectId = e.ProjectId,
        IssueId = e.IssueId,
        Status = e.Status,
        StartedById = e.StartedById,
        FinalValue = e.FinalValue,
        FinalEstimatePointId = e.FinalEstimatePointId,
        RevealedAt = ResponseValues.Utc(e.RevealedAt),
        FinalizedAt = ResponseValues.Utc(e.FinalizedAt),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };
}
