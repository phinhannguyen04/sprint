using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Projects;
using Devlane.Domain.Projects;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.Projects;

public abstract class ProjectsControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
    /// <summary>Bảng ánh xạ các lỗi project sang 404.</summary>
    protected static (ProjectError, int, string)[] Nf(string msg) => [(ProjectError.NotFound, 404, msg), (ProjectError.Forbidden, 404, msg)];
    /// <summary>Trả về phản hồi 200 với dữ liệu.</summary>
    protected static IResult Ok(Dictionary<string, object?> d) => Results.Ok(d);
    /// <summary>Chuyển danh sách sang JSON và trả về 200.</summary>
    protected static IResult List<T>(IEnumerable<T> xs, Func<T, Dictionary<string, object?>> f) => Results.Ok(xs.Select(f).ToList());
    /// <summary>Chạy một action và chuyển lỗi project thành phản hồi theo bảng ánh xạ.</summary>
    protected static async Task<IResult> Run(Func<Task<IResult>> f, string fail, params (ProjectError Code, int Status, string Msg)[] map)
    {
        try
        {
            return await f();
        }
        catch (BadBody b)
        {
            return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400);
        }
        catch (ProjectException e)
        {
            foreach (var m in map)
            {
                if (m.Code == e.Code)
                {
                    return Err(m.Status, m.Msg);
                }
            }
            return Err(500, fail);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine($"[projects] {fail}: {ex}");
            return Err(500, fail);
        }
    }
    /// <summary>Gộp nhiều bảng ánh xạ lỗi.</summary>
    protected static (ProjectError, int, string)[] Cat(params (ProjectError, int, string)[][] parts) => parts.SelectMany(p => p).ToArray();
    /// <summary>Trả về lỗi 400.</summary>
    protected static IResult Invalid(string what) => Err(400, what);
    protected static readonly (ProjectError, int, string) Bad400Ident = (ProjectError.IdentifierTooLong, 400, "project identifier must be at most 7 characters");
    protected static readonly (ProjectError, int, string) Bad400Net = (ProjectError.InvalidNetwork, 400, "network must be public or secret");
    /// <summary>Reads the shared create/update project fields (Go applied identical emoji/icon_prop rules to both).</summary>
    protected static ProjectPatch ReadPatch(Body b, bool update)
    {
        var p = new ProjectPatch
        {
            Description = b.Str("description"),
            Timezone = b.Str("timezone"),
            CoverImage = b.Str("cover_image"),
            Emoji = b.Str("emoji"),
            GuestViewAllFeatures = b.Bool("guest_view_all_features"),
            Network = b.Short("network"),
            ModuleView = b.Bool("module_view"),
            CycleView = b.Bool("cycle_view"),
            IssueViewsView = b.Bool("issue_views_view"),
            PageView = b.Bool("page_view"),
            IntakeView = b.Bool("intake_view"),
            IsTimeTrackingEnabled = b.Bool("is_time_tracking_enabled"),
        };
        if (update)
        {
            p.ArchiveIn = b.Int("archive_in");
            p.CloseIn = b.Int("close_in");
            var name = b.Str("name");
            if (!string.IsNullOrEmpty(name))
            {
                p.Name = name;
            }
            var ident = b.Str("identifier");
            if (!string.IsNullOrEmpty(ident))
            {
                p.Identifier = ident;
            }
        }
        var icon = b.Obj("icon_prop");
        if (!string.IsNullOrEmpty(p.Emoji))
        {
            p.IconProp = new JsonObject();
        }
        else if (icon is { Count: > 0 })
        {
            p.IconProp = icon;
        }
        var lead = b.Str("project_lead_id");
        if (lead is not null)
        {
            p.LeadSet = true;
            if (lead != "")
            {
                p.Lead = Guid.TryParse(lead, out var g) ? g : throw new BadBody("Invalid project_lead_id", "must be a valid UUID");
            }
        }
        var asg = b.Str("default_assignee_id");
        if (asg is not null)
        {
            p.AssigneeSet = true;
            if (asg != "")
            {
                p.Assignee = Guid.TryParse(asg, out var g) ? g : throw new BadBody("Invalid default_assignee_id", "must be a valid UUID");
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
    protected static Task<IResult> SetArchived(string slug, string projectId, bool archived, ProjectService s, HttpContext c) => Run(async () =>
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        await s.SetArchivedAsync(slug, pid, c.Me().Id, archived, c.RequestAborted);
        return Results.NoContent();
    }, "Failed to update project", Nf("Project not found"));
    /// <summary>Đọc mảng states từ body để sắp xếp.</summary>
    protected static List<(string Id, double Seq)> ReadStatesArray(Body b)
    {
        var list = new List<(string, double)>();
        if (b.Root.TryGetProperty("states", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var it in arr.EnumerateArray())
            {
                list.Add((it.ValueKind == JsonValueKind.Object && it.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString()! : "",
                          it.ValueKind == JsonValueKind.Object && it.TryGetProperty("sequence", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetDouble() : 0));
            }
        }
        return list;
    }
    protected static (ProjectError, int, string)[] FavMap => [
        (ProjectError.FavWorkspace, 404, "Not found"), (ProjectError.FavForbidden, 404, "Not found"), (ProjectError.FavNotFound, 404, "Not found"),
        (ProjectError.FavBadEntity, 400, "unsupported favorite entity type"), (ProjectError.FavBadParent, 400, "parent must be one of your folders"),
        (ProjectError.FavBadName, 400, "name is required")];
}
