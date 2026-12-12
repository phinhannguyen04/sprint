using System.Text.Json.Nodes;
using Devlane.Application.Common;
using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

/// <summary>Chuyển entity của CyclesModules thành dữ liệu trả về.</summary>
public static class CyclesModulesResponseMappings
{
    /// <summary>Dữ liệu trả về của cycle.</summary>
    public static CycleResponse ToResponse(this Cycle e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = ResponseValues.Text(e.Description),
        StartDate = ResponseValues.Utc(e.StartDate),
        EndDate = ResponseValues.Utc(e.EndDate),
        Status = e.Status ?? "",
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        IssueCount = e.IssueCount != 0 ? e.IssueCount : null,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        OwnedById = e.OwnedById,
        UpdatedById = e.UpdatedById,
        SortOrder = e.SortOrder,
        ArchivedAt = ResponseValues.Utc(e.ArchivedAt),
        Timezone = e.Timezone ?? "",
        Version = e.Version,
        ProgressSnapshot = e.HasSnapshot() ? JsonNode.Parse(e.ProgressSnapshot!) : null,
    };

    /// <summary>Dữ liệu trả về của module.</summary>
    public static ModuleResponse ToResponse(this Module e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = ResponseValues.Text(e.Description),
        StartDate = ResponseValues.Utc(e.StartDate),
        TargetDate = ResponseValues.Utc(e.TargetDate),
        Status = e.Status ?? "",
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        IssueCount = e.IssueCount != 0 ? e.IssueCount : null,
        LeadId = e.LeadId,
        MemberIds = e.MemberIds,
        SortOrder = e.SortOrder,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của liên kết của module.</summary>
    public static ModuleLinkResponse ToResponse(this ModuleLink e) => new()
    {
        Id = e.Id,
        Title = e.Title,
        Url = e.Url,
        ModuleId = e.ModuleId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };
}
