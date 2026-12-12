using Devlane.Application.Common;
using Devlane.Domain.ViewsPages;

namespace Devlane.Application.ViewsPages;

/// <summary>Chuyển entity của ViewsPages thành dữ liệu trả về.</summary>
public static class ViewsPagesResponseMappings
{
    /// <summary>Dữ liệu trả về của view.</summary>
    public static IssueViewResponse ToResponse(this IssueView e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = ResponseValues.Text(e.Description),
        Query = ResponseValues.Object(e.Query) ?? [],
        Filters = ResponseValues.FilledObject(e.Filters),
        DisplayFilters = ResponseValues.FilledObject(e.DisplayFilters),
        DisplayProperties = ResponseValues.FilledObject(e.DisplayProperties),
        RichFilters = ResponseValues.FilledObject(e.RichFilters),
        Access = e.AccessLevel,
        SortOrder = e.SortOrder,
        LogoProps = ResponseValues.FilledObject(e.LogoProps),
        OwnedById = e.OwnedById,
        IsLocked = e.IsLocked,
        WorkspaceId = e.WorkspaceId,
        ProjectId = e.ProjectId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        IsFavorite = e.IsFavorite ? true : null,
    };

    /// <summary>Dữ liệu trả về của trang.</summary>
    public static PageResponse ToResponse(this Page e) => new()
    {
        Id = e.Id,
        Name = e.Name ?? "",
        DescriptionHtml = ResponseValues.Text(e.DescriptionHtml),
        OwnedById = e.OwnedById,
        WorkspaceId = e.WorkspaceId,
        Access = e.AccessLevel,
        Color = ResponseValues.Text(e.Color),
        ParentId = e.ParentId,
        ArchivedAt = ResponseValues.Utc(e.ArchivedAt),
        IsLocked = e.IsLocked,
        ViewProps = ResponseValues.FilledObject(e.ViewProps),
        LogoProps = ResponseValues.FilledObject(e.LogoProps),
        IsGlobal = e.IsGlobal,
        MovedToPage = e.MovedToPage,
        MovedToProject = e.MovedToProject,
        SortOrder = e.SortOrder,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của phiên bản trang.</summary>
    public static PageVersionResponse ToResponse(this PageVersion e) => new()
    {
        Id = e.Id,
        PageId = e.PageId,
        WorkspaceId = e.WorkspaceId,
        OwnedById = e.OwnedById,
        LastSavedAt = ResponseValues.Utc(e.LastSavedAt),
        DescriptionHtml = ResponseValues.Text(e.DescriptionHtml),
        DescriptionStripped = ResponseValues.Text(e.DescriptionStripped),
        DescriptionJson = ResponseValues.FilledObject(e.DescriptionJson),
        SubPagesData = ResponseValues.FilledObject(e.SubPagesData),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };

    /// <summary>Dữ liệu trả về của sticky.</summary>
    public static StickyResponse ToResponse(this Sticky e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Color = e.Color,
        Description = ResponseValues.Text(e.Description),
        SortOrder = e.SortOrder,
        WorkspaceId = e.WorkspaceId,
        OwnerId = e.OwnerId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của liên kết nhanh.</summary>
    public static WorkspaceUserLinkResponse ToResponse(this WorkspaceUserLink e) => new()
    {
        Id = e.Id,
        Title = ResponseValues.Text(e.Title),
        Url = e.Url,
        Metadata = ResponseValues.FilledObject(e.Metadata),
        OwnerId = e.OwnerId,
        WorkspaceId = e.WorkspaceId,
        ProjectId = e.ProjectId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };
}
