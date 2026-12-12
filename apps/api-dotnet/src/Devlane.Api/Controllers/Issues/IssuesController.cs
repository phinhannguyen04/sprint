using System.Globalization;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Issues;
using Devlane.Api.Errors;
using Devlane.Application.Issues;
using Devlane.Application.Users;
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
    [IssueErrors("Failed to list draft issues")]
    [ErrorResponse(IssueError.WorkspaceDenied, 404, "Not found")]
    public async Task<IResult> ListDraftIssues([FromRoute] string slug)
    {
        var (l, o) = Paging(HttpContext);
        return JsonList(await issueService.ListDraftsForWorkspaceAsync(slug, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToResponse());
    }

    /// <summary>API: liệt kê issue đã lưu trữ của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/archived-issues/")]
    [IssueErrors("Failed to list archived issues")]
    [ErrorResponse(IssueError.WorkspaceDenied, 404, "Not found")]
    public async Task<IResult> ListArchivedIssues([FromRoute] string slug)
    {
        var (l, o) = Paging(HttpContext);
        return JsonList(await issueService.ListArchivedForWorkspaceAsync(slug, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToResponse());
    }

    /// <summary>API: liệt kê issue của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/")]
    [IssueErrors("Failed to list issues")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    public async Task<IResult> ListIssues([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        var (l, o) = Paging(HttpContext);
        return JsonList(await issueService.ListAsync(slug, projectId, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToResponse());
    }

    /// <summary>API: tạo issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/")]
    [IssueErrors("Failed to create issue", ValidatesFields = true)]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    public async Task<IResult> CreateIssue([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateIssueRequest? b)
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.Name))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("name"));
        }
        DateTime? start = null, target = null;
        if (!string.IsNullOrEmpty(b.StartDate))
        {
            if (!DateTime.TryParseExact(b.StartDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
            {
                return Err(400, "Invalid start_date");
            }
            start = d;
        }
        if (!string.IsNullOrEmpty(b.TargetDate))
        {
            if (!DateTime.TryParseExact(b.TargetDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
            {
                return Err(400, "Invalid target_date");
            }
            target = d;
        }
        var issue = await issueService.CreateAsync(slug, projectId, HttpContext.Me().Id, b.Name, b.Description ?? "", b.Priority ?? "", b.StateId, b.AssigneeIds, b.LabelIds, start, target, b.ParentId, b.IsDraft ?? false, HttpContext.RequestAborted);
        return Results.Json(issue.ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/")]
    [IssueErrors("Failed to get issue", NotFound = "Issue not found")]
    public async Task<IResult> GetIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        Results.Ok((await issueService.GetAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật issue.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/")]
    [IssueErrors("Failed to update issue", NotFound = "Issue not found", ValidatesFields = true)]
    public async Task<IResult> UpdateIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] UpdateIssueRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        var patch = new IssuePatch
        {
            StateId = b.StateId,
            ParentId = b.ParentId,
            AssigneeIds = b.AssigneeIds,
            LabelIds = b.LabelIds,
            IsDraft = b.IsDraft,
            SortOrder = b.SortOrder,
            Description = b.DescriptionHtml ?? b.Description,
        };
        if (!string.IsNullOrEmpty(b.Name))
        {
            patch.Name = b.Name;
        }
        if (!string.IsNullOrEmpty(b.Priority))
        {
            patch.Priority = b.Priority;
        }
        var sd = IssueRequestRules.UpdatableDate(b.StartDate);
        if (!sd.Ok)
        {
            return Err(400, "Invalid start_date");
        }
        var td = IssueRequestRules.UpdatableDate(b.TargetDate);
        if (!td.Ok)
        {
            return Err(400, "Invalid target_date");
        }
        (patch.StartDateSet, patch.StartDate) = (sd.Set, sd.Value);
        (patch.TargetDateSet, patch.TargetDate) = (td.Set, td.Value);
        if (!string.IsNullOrEmpty(b.Type))
        {
            patch.Type = b.Type;
        }
        if (b.EstimatePointId is not null)
        {
            patch.EstimateSet = true;
            if (b.EstimatePointId != "")
            {
                if (!Guid.TryParse(b.EstimatePointId, out var g))
                {
                    return Err(400, "Invalid estimate_point_id");
                }
                patch.EstimatePointId = g;
            }
        }
        return Results.Ok((await issueService.UpdateAsync(slug, projectId, pk, HttpContext.Me().Id, patch, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/")]
    [IssueErrors("Failed to delete issue", NotFound = "Issue not found")]
    public async Task<IResult> DeleteIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    )
    {
        await issueService.DeleteAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê người nhận của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/")]
    [IssueErrors("Failed to list assignees", NotFound = "Issue not found")]
    public async Task<IResult> ListAssignees(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        Results.Ok(await issueService.ListAssigneesAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: thêm người nhận.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/")]
    [IssueErrors("Failed to add assignee", NotFound = "Issue not found")]
    public async Task<IResult> AddAssignees(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] AddAssigneeRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (b.AssigneeId is null || b.AssigneeId == Guid.Empty)
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("assignee_id"));
        }
        await issueService.AddAssigneeAsync(slug, projectId, pk, HttpContext.Me().Id, b.AssigneeId.Value, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: thay toàn bộ người nhận.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/")]
    [IssueErrors("Failed to update assignees", NotFound = "Issue not found")]
    public async Task<IResult> ReplaceAssignees(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] ReplaceAssigneesRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        await issueService.ReplaceAssigneesAsync(slug, projectId, pk, HttpContext.Me().Id, b.AssigneeIds ?? [], HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: gỡ một người nhận.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/assignees/{assigneeId}/")]
    [IssueErrors("Failed to remove assignee", NotFound = "Issue not found")]
    public async Task<IResult> RemoveAssignee(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [RouteGuid("Invalid assignee ID")] Guid assigneeId
    )
    {
        await issueService.RemoveAssigneeAsync(slug, projectId, pk, HttpContext.Me().Id, assigneeId, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê lịch sử mô tả.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/description-versions/")]
    [IssueErrors("Failed to list description versions", NotFound = "Issue not found")]
    public async Task<IResult> ListDescriptionVersions(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        JsonList(await issueService.ListDescriptionVersionsAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToResponse());

    /// <summary>API: khôi phục một phiên bản mô tả.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/description-versions/{versionId}/restore/")]
    [IssueErrors("Failed to restore description version", NotFound = "Issue not found")]
    public async Task<IResult> RestoreDescriptionVersion(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [RouteGuid("Invalid version ID")] Guid versionId
    )
    {
        return Results.Ok((await issueService.RestoreDescriptionVersionAsync(slug, projectId, pk, versionId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: liệt kê hoạt động của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/activities/")]
    [IssueErrors("Failed to list activities", NotFound = "Issue not found")]
    public async Task<IResult> ListActivities(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        JsonList(await issueService.ListActivitiesAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted), a => a.ToResponse());

    /// <summary>API: kiểm tra trạng thái theo dõi issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/subscribe/")]
    [IssueErrors("Failed to check subscription", NotFound = "Issue not found")]
    public async Task<IResult> GetSubscription(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        Results.Ok(new Dictionary<string, object?> { ["subscribed"] = await issueService.IsSubscribedAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted) });

    /// <summary>API: theo dõi issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/subscribe/")]
    [IssueErrors("Failed to subscribe", NotFound = "Issue not found")]
    public async Task<IResult> Subscribe(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    )
    {
        await issueService.SubscribeAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: huỷ theo dõi issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/subscribe/")]
    [IssueErrors("Failed to unsubscribe", NotFound = "Issue not found")]
    public async Task<IResult> Unsubscribe(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    )
    {
        await issueService.UnsubscribeAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê quan hệ của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-relation/")]
    [IssueErrors("Failed to list relations", NotFound = "Not found")]
    public async Task<IResult> GetRelations(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        Results.Ok(await issueService.ListRelationsAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: tạo quan hệ giữa các issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-relation/")]
    [IssueErrors("Failed to create relations", NotFound = "Not found")]
    public async Task<IResult> CreateRelation(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] CreateRelationRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.RelationType))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("relation_type"));
        }
        if (b.Issues is null)
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("issues"));
        }
        var added = await issueService.CreateRelationsAsync(slug, projectId, pk, HttpContext.Me().Id, b.RelationType, b.Issues, HttpContext.RequestAborted);
        return Results.Json(added.Select(i => i.ToResponse()).ToList(), statusCode: 201);
    }

    /// <summary>API: xoá quan hệ giữa các issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/remove-relation/")]
    [IssueErrors("Failed to remove relation", NotFound = "Not found")]
    public async Task<IResult> RemoveRelation(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] RemoveRelationRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.RelationType))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("relation_type"));
        }
        if (b.RelatedIssue is null || b.RelatedIssue == Guid.Empty)
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("related_issue"));
        }
        await issueService.RemoveRelationAsync(slug, projectId, pk, HttpContext.Me().Id, b.RelationType, b.RelatedIssue.Value, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê cảm xúc của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/reactions/")]
    [IssueErrors("Failed to list reactions", NotFound = "Not found")]
    public async Task<IResult> ListReactions(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        JsonList(await issueService.ListReactionsAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted), r => r.ToResponse("issue_id"));

    /// <summary>API: thêm cảm xúc vào issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/reactions/")]
    [IssueErrors("Failed to add reaction", NotFound = "Not found")]
    [ErrorResponse(IssueError.ReactionExists, 409, "Already reacted")]
    public async Task<IResult> AddReaction(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] ReactionRequest? b
    )
    {
        if (string.IsNullOrEmpty(b?.Reaction))
        {
            return Err(400, "Invalid request");
        }
        var r = await issueService.AddReactionAsync(slug, projectId, pk, HttpContext.Me().Id, b.Reaction, HttpContext.RequestAborted);
        return Results.Json(r.ToResponse("issue_id"), statusCode: 201);
    }

    /// <summary>API: gỡ cảm xúc khỏi issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/reactions/{reaction}/")]
    [IssueErrors("Failed to remove reaction", NotFound = "Not found")]
    public async Task<IResult> DeleteReaction(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [FromRoute] string reaction
    )
    {
        if (reaction == "")
        {
            return Err(400, "Reaction is required");
        }
        await issueService.RemoveReactionAsync(slug, projectId, pk, HttpContext.Me().Id, reaction, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lưu trữ issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/archive/")]
    [IssueErrors("Failed to archive work item", NotFound = "Not found")]
    public async Task<IResult> Archive(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    )
    {
        await issueService.ArchiveAsync(slug, projectId, pk, HttpContext.Me().Id, true, HttpContext.RequestAborted);
        return Results.Ok(new { status = "archived" });
    }

    /// <summary>API: bỏ lưu trữ issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/archive/")]
    [IssueErrors("Failed to restore work item", NotFound = "Not found")]
    public async Task<IResult> Unarchive(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    )
    {
        await issueService.ArchiveAsync(slug, projectId, pk, HttpContext.Me().Id, false, HttpContext.RequestAborted);
        return Results.Ok(new { status = "restored" });
    }

    /// <summary>API: chuyển đổi giữa issue và epic.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/convert/")]
    [IssueErrors("Failed to convert work item", NotFound = "Not found")]
    [ErrorResponse(IssueError.EpicHasChildren, 409, "Move or remove the epic's work items before converting it back.")]
    public async Task<IResult> Convert(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] ConvertIssueRequest? b
    )
    {
        if (b?.IsEpic is not { } isEpic)
        {
            return Err(400, "is_epic is required");
        }
        return Results.Ok((await issueService.ConvertAsync(slug, projectId, pk, HttpContext.Me().Id, isEpic, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: chuyển issue sang project khác.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/move/")]
    [IssueErrors("Failed to move work item", NotFound = "Not found")]
    [ErrorResponse(IssueError.MoveSameProject, 400, "Work item is already in that project.")]
    public async Task<IResult> Move(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] MoveRequest? b
    )
    {
        if (string.IsNullOrEmpty(b?.TargetProjectId))
        {
            return Err(400, "target_project_id is required");
        }
        if (!Guid.TryParse(b.TargetProjectId, out var target))
        {
            return Err(400, "Invalid target project ID");
        }
        return Results.Ok((await issueService.MoveAsync(slug, projectId, pk, HttpContext.Me().Id, target, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: liệt kê issue đã lưu trữ của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/archived-issues/")]
    [IssueErrors("Failed to list archived work items", NotFound = "Not found")]
    public async Task<IResult> ListProjectArchived(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId
    )
    {
        var (l, o) = Paging(HttpContext);
        return JsonList(await issueService.ListArchivedAsync(slug, projectId, HttpContext.Me().Id, l, o, HttpContext.RequestAborted), i => i.ToResponse());
    }

    /// <summary>API: cập nhật nhiều issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/update/")]
    [IssueErrors("Failed to update work items", NotFound = "Not found")]
    [ErrorResponse(IssueError.InvalidPriority, 400, "Invalid priority or state for this project")]
    [ErrorResponse(IssueError.InvalidState, 400, "Invalid priority or state for this project")]
    public async Task<IResult> BulkUpdate([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] BulkUpdateIssuesRequest? b)
    {
        if (b?.IssueIds is not { Count: > 0 } ids)
        {
            return Err(400, "issue_ids is required");
        }
        var n = await issueService.BulkUpdateAsync(slug, projectId, HttpContext.Me().Id, ids, b.Priority, b.StateId, HttpContext.RequestAborted);
        return Results.Ok(new { affected = n });
    }

    /// <summary>API: lưu trữ nhiều issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/archive/")]
    [IssueErrors("Failed to archive work items", NotFound = "Not found")]
    public async Task<IResult> BulkArchive([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] BulkArchiveIssuesRequest? b)
    {
        if (b?.IssueIds is not { Count: > 0 } ids)
        {
            return Err(400, "issue_ids is required");
        }
        return Results.Ok(new { affected = await issueService.BulkArchiveAsync(slug, projectId, HttpContext.Me().Id, ids, b.Archived ?? true, HttpContext.RequestAborted) });
    }

    /// <summary>API: xoá nhiều issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/delete/")]
    [IssueErrors("Failed to delete work items", NotFound = "Not found")]
    public async Task<IResult> BulkDelete([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] BulkIssuesRequest? b)
    {
        if (b?.IssueIds is not { Count: > 0 } ids)
        {
            return Err(400, "issue_ids is required");
        }
        return Results.Ok(new { affected = await issueService.BulkDeleteAsync(slug, projectId, HttpContext.Me().Id, ids, HttpContext.RequestAborted) });
    }

    /// <summary>API: sắp xếp lại thứ tự issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues-bulk/reorder/")]
    [IssueErrors("Failed to reorder work items", NotFound = "Not found")]
    public async Task<IResult> BulkReorder([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] BulkIssuesRequest? b)
    {
        if (b?.IssueIds is not { Count: > 0 } ids)
        {
            return Err(400, "issue_ids is required");
        }
        await issueService.ReorderAsync(slug, projectId, HttpContext.Me().Id, ids, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
