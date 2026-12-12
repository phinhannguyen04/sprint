using System.Globalization;
using Devlane.Api.Common;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Issues;

[ApiController]
[Authorize]
public sealed class IssuesController(
    IssueService issueService
) : IssuesControllerBase
{
    /// <summary>API: liệt kê issue nháp của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/draft-issues/")]
    public Task<IResult> ListDraftIssues([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        {
            var (l, o) = Paging(HttpContext);
            return JsonList(await issueService.ListDraftsForWorkspaceAsync(slug, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToJson());
        }, "Failed to list draft issues", (IssueError.WorkspaceDenied, 404, "Not found"));

    /// <summary>API: liệt kê issue đã lưu trữ của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/archived-issues/")]
    public Task<IResult> ListArchivedIssues([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        {
            var (l, o) = Paging(HttpContext);
            return JsonList(await issueService.ListArchivedForWorkspaceAsync(slug, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToJson());
        }, "Failed to list archived issues", (IssueError.WorkspaceDenied, 404, "Not found"));

    /// <summary>API: liệt kê issue của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/")]
    public Task<IResult> ListIssues([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var (l, o) = Paging(HttpContext);
            return JsonList(await issueService.ListAsync(slug, pid, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToJson());
        }, "Failed to list issues", (IssueError.Denied, 404, "Not found"));

    /// <summary>API: tạo issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/")]
    public Task<IResult> CreateIssue([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            var name = b.Str("name");
            var description = b.Str("description");
            var priority = b.Str("priority");
            var stateId = b.Uuid("state_id");
            var parentId = b.Uuid("parent_id");
            var sd = b.Str("start_date");
            var td = b.Str("target_date");
            var assignees = b.UuidList("assignee_ids");
            var labels = b.UuidList("label_ids");
            var isDraft = b.Bool("is_draft") ?? false;
            if (string.IsNullOrEmpty(name))
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("Name"));
            }
            DateTime? start = null, target = null;
            if (!string.IsNullOrEmpty(sd))
            {
                if (!DateTime.TryParseExact(sd, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
                {
                    return Err(400, "Invalid start_date");
                }
                start = d;
            }
            if (!string.IsNullOrEmpty(td))
            {
                if (!DateTime.TryParseExact(td, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
                {
                    return Err(400, "Invalid target_date");
                }
                target = d;
            }
            var issue = await issueService.CreateAsync(slug, pid, HttpContext.Me().Id, name, description ?? "", priority ?? "", stateId, assignees, labels, start, target, parentId, isDraft, HttpContext.RequestAborted);
            return Results.Json(issue.ToJson(), statusCode: 201);
        }, "Failed to create issue", Cat([(IssueError.Denied, 404, "Not found")], Invalid));

    /// <summary>API: lấy một issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/")]
    public Task<IResult> GetIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : Ok((await issueService.GetAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()),
        "Failed to get issue", Nf("Issue not found"));

    /// <summary>API: cập nhật issue.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/")]
    public Task<IResult> UpdateIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            var patch = new IssuePatch();
            var name = b.Str("name");
            var descHtml = b.Str("description_html");
            var desc = b.Str("description");
            var priority = b.Str("priority");
            patch.StateId = b.Uuid("state_id");
            patch.ParentId = b.Uuid("parent_id");
            var sd = b.UpdatableDate("start_date");
            var td = b.UpdatableDate("target_date");
            patch.AssigneeIds = b.UuidList("assignee_ids");
            patch.LabelIds = b.UuidList("label_ids");
            patch.IsDraft = b.Bool("is_draft");
            var type = b.Str("type");
            var est = b.Str("estimate_point_id");
            patch.SortOrder = b.Dbl("sort_order");
            if (!string.IsNullOrEmpty(name))
            {
                patch.Name = name;
            }
            if (!string.IsNullOrEmpty(priority))
            {
                patch.Priority = priority;
            }
            patch.Description = descHtml ?? desc;
            if (!sd.Ok)
            {
                return Err(400, "Invalid start_date");
            }
            if (!td.Ok)
            {
                return Err(400, "Invalid target_date");
            }
            (patch.StartDateSet, patch.StartDate) = (sd.Set, sd.Value);
            (patch.TargetDateSet, patch.TargetDate) = (td.Set, td.Value);
            if (!string.IsNullOrEmpty(type))
            {
                patch.Type = type;
            }
            if (est is not null)
            {
                patch.EstimateSet = true;
                if (est != "")
                {
                    if (!Guid.TryParse(est, out var g))
                    {
                        return Err(400, "Invalid estimate_point_id");
                    }
                    patch.EstimatePointId = g;
                }
            }
            return Ok((await issueService.UpdateAsync(slug, pid, iid, HttpContext.Me().Id, patch, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update issue", Cat(Nf("Issue not found"), Invalid));

    /// <summary>API: xoá issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/")]
    public Task<IResult> DeleteIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            await issueService.DeleteAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete issue", Nf("Issue not found"));

    /// <summary>API: liệt kê người nhận của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/")]
    public Task<IResult> ListAssignees(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : Results.Ok(await issueService.ListAssigneesAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted)),
        "Failed to list assignees", Nf("Issue not found"));

    /// <summary>API: thêm người nhận.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/")]
    public Task<IResult> AddAssignees(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            var aid = b.Uuid("assignee_id");
            if (aid is null || aid == Guid.Empty)
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("AssigneeID"));
            }
            await issueService.AddAssigneeAsync(slug, pid, iid, HttpContext.Me().Id, aid.Value, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to add assignee", Nf("Issue not found"));

    /// <summary>API: thay toàn bộ người nhận.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/")]
    public Task<IResult> ReplaceAssignees(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            await issueService.ReplaceAssigneesAsync(slug, pid, iid, HttpContext.Me().Id, b.UuidList("assignee_ids") ?? [], HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to update assignees", Nf("Issue not found"));

    /// <summary>API: gỡ một người nhận.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/{assigneeId}/")]
    public Task<IResult> RemoveAssignee(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk,
        [FromRoute] string assigneeId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            if (!Guid.TryParse(assigneeId, out var aid))
            {
                return Err(400, "Invalid assignee ID");
            }
            await issueService.RemoveAssigneeAsync(slug, pid, iid, HttpContext.Me().Id, aid, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove assignee", Nf("Issue not found"));

    /// <summary>API: liệt kê lịch sử mô tả.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/description-versions/")]
    public Task<IResult> ListDescriptionVersions(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await issueService.ListDescriptionVersionsAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToJson()),
        "Failed to list description versions", Nf("Issue not found"));

    /// <summary>API: khôi phục một phiên bản mô tả.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/description-versions/{versionId}/restore/")]
    public Task<IResult> RestoreDescriptionVersion(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk,
        [FromRoute] string versionId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            if (!Guid.TryParse(versionId, out var vid))
            {
                return Err(400, "Invalid version ID");
            }
            return Ok((await issueService.RestoreDescriptionVersionAsync(slug, pid, iid, vid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
        }, "Failed to restore description version", Nf("Issue not found"));

    /// <summary>API: liệt kê hoạt động của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/activities/")]
    public Task<IResult> ListActivities(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await issueService.ListActivitiesAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted), a => a.ToJson()),
        "Failed to list activities", Nf("Issue not found"));

    /// <summary>API: kiểm tra trạng thái theo dõi issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/subscribe/")]
    public Task<IResult> GetSubscription(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e!
        : Results.Ok(new Dictionary<string, object?> { ["subscribed"] = await issueService.IsSubscribedAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted) }),
        "Failed to check subscription", Nf("Issue not found"));

    /// <summary>API: theo dõi issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/subscribe/")]
    public Task<IResult> Subscribe(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            await issueService.SubscribeAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to subscribe", Nf("Issue not found"));

    /// <summary>API: huỷ theo dõi issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/subscribe/")]
    public Task<IResult> Unsubscribe(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            await issueService.UnsubscribeAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to unsubscribe", Nf("Issue not found"));

    /// <summary>API: liệt kê quan hệ của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-relation/")]
    public Task<IResult> GetRelations(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : Results.Ok(await issueService.ListRelationsAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted)),
        "Failed to list relations", Nf("Not found"));

    /// <summary>API: tạo quan hệ giữa các issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-relation/")]
    public Task<IResult> CreateRelation(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            var type = b.Str("relation_type");
            var list = b.UuidList("issues");
            if (string.IsNullOrEmpty(type))
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("RelationType"));
            }
            if (list is null)
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("Issues"));
            }
            var added = await issueService.CreateRelationsAsync(slug, pid, iid, HttpContext.Me().Id, type, list, HttpContext.RequestAborted);
            return Results.Json(added.Select(i => i.ToJson()).ToList(), statusCode: 201);
        }, "Failed to create relations", Nf("Not found"));

    /// <summary>API: xoá quan hệ giữa các issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/remove-relation/")]
    public Task<IResult> RemoveRelation(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            var type = b.Str("relation_type");
            var rel = b.Uuid("related_issue");
            if (string.IsNullOrEmpty(type))
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("RelationType"));
            }
            if (rel is null || rel == Guid.Empty)
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("RelatedIssue"));
            }
            await issueService.RemoveRelationAsync(slug, pid, iid, HttpContext.Me().Id, type, rel.Value, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove relation", Nf("Not found"));

    /// <summary>API: liệt kê cảm xúc của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/reactions/")]
    public Task<IResult> ListReactions(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await issueService.ListReactionsAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted), r => r.ToJson("issue_id")),
        "Failed to list reactions", Nf("Not found"));

    /// <summary>API: thêm cảm xúc vào issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/reactions/")]
    public Task<IResult> AddReaction(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            var re = b?.Str("reaction");
            if (string.IsNullOrEmpty(re))
            {
                return Err(400, "Invalid request");
            }
            var r = await issueService.AddReactionAsync(slug, pid, iid, HttpContext.Me().Id, re, HttpContext.RequestAborted);
            return Results.Json(r.ToJson("issue_id"), statusCode: 201);
        }, "Failed to add reaction", [.. Nf("Not found"), (IssueError.ReactionExists, 409, "Already reacted")]);

    /// <summary>API: gỡ cảm xúc khỏi issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/reactions/{reaction}/")]
    public Task<IResult> DeleteReaction(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk,
        [FromRoute] string reaction
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            if (reaction == "")
            {
                return Err(400, "Reaction is required");
            }
            await issueService.RemoveReactionAsync(slug, pid, iid, HttpContext.Me().Id, reaction, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove reaction", Nf("Not found"));

    /// <summary>API: lưu trữ issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/archive/")]
    public Task<IResult> Archive(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            await issueService.ArchiveAsync(slug, pid, iid, HttpContext.Me().Id, true, HttpContext.RequestAborted);
            return Results.Ok(new { status = "archived" });
        }, "Failed to archive work item", Nf("Not found"));

    /// <summary>API: bỏ lưu trữ issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/archive/")]
    public Task<IResult> Unarchive(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            await issueService.ArchiveAsync(slug, pid, iid, HttpContext.Me().Id, false, HttpContext.RequestAborted);
            return Results.Ok(new { status = "restored" });
        }, "Failed to restore work item", Nf("Not found"));

    /// <summary>API: chuyển đổi giữa issue và epic.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/convert/")]
    public Task<IResult> Convert(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            bool? isEpic = null;
            try
            {
                isEpic = (await Body.ReadAsync(HttpContext))?.Bool("is_epic");
            }
            catch (BadBody) { }
            if (isEpic is null)
            {
                return Err(400, "is_epic is required");
            }
            return Ok((await issueService.ConvertAsync(slug, pid, iid, HttpContext.Me().Id, isEpic.Value, HttpContext.RequestAborted)).ToJson());
        }, "Failed to convert work item", [.. Nf("Not found"), (IssueError.EpicHasChildren, 409, "Move or remove the epic's work items before converting it back.")]);

    /// <summary>API: chuyển issue sang project khác.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/move/")]
    public Task<IResult> Move(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e))
            {
                return e!;
            }
            string? target = null;
            try
            {
                target = (await Body.ReadAsync(HttpContext))?.Str("target_project_id");
            }
            catch (BadBody) { }
            if (string.IsNullOrEmpty(target))
            {
                return Err(400, "target_project_id is required");
            }
            if (!Guid.TryParse(target, out var tid))
            {
                return Err(400, "Invalid target project ID");
            }
            return Ok((await issueService.MoveAsync(slug, pid, iid, HttpContext.Me().Id, tid, HttpContext.RequestAborted)).ToJson());
        }, "Failed to move work item", [.. Nf("Not found"), (IssueError.MoveSameProject, 400, "Work item is already in that project.")]);

    /// <summary>API: liệt kê issue đã lưu trữ của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/archived-issues/")]
    public Task<IResult> ListProjectArchived(
        [FromRoute] string slug,
        [FromRoute] string projectId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var (l, o) = Paging(HttpContext);
            return JsonList(await issueService.ListArchivedAsync(slug, pid, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToJson());
        }, "Failed to list archived work items", Nf("Not found"));

    /// <summary>API: cập nhật nhiều issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/update/")]
    public Task<IResult> BulkUpdate([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var (ids, b) = await BulkIds(HttpContext);
            if (ids is null)
            {
                return Err(400, "issue_ids is required");
            }
            var n = await issueService.BulkUpdateAsync(slug, pid, HttpContext.Me().Id, ids, b!.Str("priority"), b.Uuid("state_id"), HttpContext.RequestAborted);
            return Results.Ok(new { affected = n });
        }, "Failed to update work items", [.. Nf("Not found"), (IssueError.InvalidPriority, 400, "Invalid priority or state for this project"), (IssueError.InvalidState, 400, "Invalid priority or state for this project")]);

    /// <summary>API: lưu trữ nhiều issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/archive/")]
    public Task<IResult> BulkArchive([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var (ids, b) = await BulkIds(HttpContext);
            if (ids is null)
            {
                return Err(400, "issue_ids is required");
            }
            var archived = true;
            try
            {
                archived = b!.Bool("archived") ?? true;
            }
            catch (BadBody)
            {
                return Err(400, "issue_ids is required");
            }
            return Results.Ok(new { affected = await issueService.BulkArchiveAsync(slug, pid, HttpContext.Me().Id, ids, archived, HttpContext.RequestAborted) });
        }, "Failed to archive work items", Nf("Not found"));

    /// <summary>API: xoá nhiều issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/delete/")]
    public Task<IResult> BulkDelete([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var (ids, _) = await BulkIds(HttpContext);
            if (ids is null)
            {
                return Err(400, "issue_ids is required");
            }
            return Results.Ok(new { affected = await issueService.BulkDeleteAsync(slug, pid, HttpContext.Me().Id, ids, HttpContext.RequestAborted) });
        }, "Failed to delete work items", Nf("Not found"));

    /// <summary>API: sắp xếp lại thứ tự issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/reorder/")]
    public Task<IResult> BulkReorder([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var (ids, _) = await BulkIds(HttpContext);
            if (ids is null)
            {
                return Err(400, "issue_ids is required");
            }
            await issueService.ReorderAsync(slug, pid, HttpContext.Me().Id, ids, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to reorder work items", Nf("Not found"));
}
