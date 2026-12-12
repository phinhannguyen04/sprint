using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Projects;
using Devlane.Application.Projects;
using Devlane.Domain.Projects;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.Projects;

public abstract class ProjectsControllerBase : ApiControllerBase
{
    /// <summary>Chuyển danh sách sang JSON và trả về 200.</summary>
    protected static IResult List<T>(IEnumerable<T> xs, Func<T, object> f) => Results.Ok(xs.Select(f).ToList());
    /// <summary>Trả về lỗi 400.</summary>
    protected static IResult Invalid(string what) => Err(400, what);
    /// <summary>Chuyển body tạo/sửa project thành patch; emoji và icon_prop dùng chung một quy tắc.</summary>
    protected static ProjectPatch ReadPatch(CreateProjectRequest b)
    {
        var p = new ProjectPatch
        {
            Description = b.Description,
            Timezone = b.Timezone,
            CoverImage = b.CoverImage,
            Emoji = b.Emoji,
            GuestViewAllFeatures = b.GuestViewAllFeatures,
            Network = b.Network,
            ModuleView = b.ModuleView,
            CycleView = b.CycleView,
            IssueViewsView = b.IssueViewsView,
            PageView = b.PageView,
            IntakeView = b.IntakeView,
            IsTimeTrackingEnabled = b.IsTimeTrackingEnabled,
        };
        if (b is UpdateProjectRequest update)
        {
            p.ArchiveIn = update.ArchiveIn;
            p.CloseIn = update.CloseIn;
            if (!string.IsNullOrEmpty(update.Name))
            {
                p.Name = update.Name;
            }
            if (!string.IsNullOrEmpty(update.Identifier))
            {
                p.Identifier = update.Identifier;
            }
        }
        if (!string.IsNullOrEmpty(p.Emoji))
        {
            p.IconProp = new JsonObject();
        }
        else if (b.IconProp is { Count: > 0 })
        {
            p.IconProp = b.IconProp;
        }
        if (b.ProjectLeadId is not null)
        {
            p.LeadSet = true;
            if (b.ProjectLeadId != "")
            {
                p.Lead = Guid.TryParse(b.ProjectLeadId, out var g) ? g : throw new BadBody("Invalid project_lead_id", "must be a valid UUID");
            }
        }
        if (b.DefaultAssigneeId is not null)
        {
            p.AssigneeSet = true;
            if (b.DefaultAssigneeId != "")
            {
                p.Assignee = Guid.TryParse(b.DefaultAssigneeId, out var g) ? g : throw new BadBody("Invalid default_assignee_id", "must be a valid UUID");
            }
        }
        return p;
    }
    /// <summary>Kiểm tra request có trường mở rộng nào của project hay không.</summary>
    protected static bool HasExtras(ProjectPatch p) =>
        p.Description is not null || p.Timezone is not null || p.CoverImage is not null || p.Emoji is not null || p.IconProp is { Count: > 0 } ||
        p.LeadSet || p.AssigneeSet || p.GuestViewAllFeatures is not null || p.Network is not null || p.ModuleView is not null ||
        p.CycleView is not null || p.IssueViewsView is not null || p.PageView is not null || p.IntakeView is not null || p.IsTimeTrackingEnabled is not null;
    /// <summary>Lưu trữ hoặc bỏ lưu trữ project.</summary>
    protected static async Task<IResult> SetArchived(string slug, string projectId, bool archived, ProjectService s, HttpContext c)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        await s.SetArchivedAsync(slug, pid, c.Me().Id, archived, c.RequestAborted);
        return Results.NoContent();
    }
}
