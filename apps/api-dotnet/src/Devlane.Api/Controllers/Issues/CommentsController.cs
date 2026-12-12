using Devlane.Api.Errors;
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
public sealed class CommentsController(
    CommentService commentService
) : IssuesControllerBase
{
    /// <summary>API: liệt kê bình luận.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/")]
    [IssueErrors("Failed to list comments")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> ListComments(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await commentService.ListAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson());

    /// <summary>API: tạo bình luận.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/")]
    [IssueErrors("Failed to create comment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> CreateComment(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    )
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
        var text = b.Str("comment");
        var access = b.Str("access");
        if (string.IsNullOrEmpty(text))
        {
            return Detail("Invalid request", IssueBodyX.RequiredDetail("Comment"));
        }
        return Results.Json((await commentService.CreateAsync(slug, pid, iid, HttpContext.Me().Id, text, access ?? "", HttpContext.RequestAborted)).ToJson(), statusCode: 201);
    }

    /// <summary>API: sửa bình luận.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/")]
    [IssueErrors("Failed to update comment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> UpdateComment(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string commentId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(commentId, out var cid))
        {
            return Err(400, "Invalid comment ID");
        }
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        var text = b.Str("comment");
        if (string.IsNullOrEmpty(text))
        {
            return Detail("Invalid request", IssueBodyX.RequiredDetail("Comment"));
        }
        return Ok((await commentService.UpdateAsync(slug, pid, cid, HttpContext.Me().Id, text, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: xoá bình luận.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/")]
    [IssueErrors("Failed to delete comment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> DeleteComment(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string commentId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(commentId, out var cid))
        {
            return Err(400, "Invalid comment ID");
        }
        await commentService.DeleteAsync(slug, pid, cid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê cảm xúc của bình luận.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/reactions/")]
    [IssueErrors("Failed to list reactions")]
    public async Task<IResult> ListReactions(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string commentId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(commentId, out var cid))
        {
            return Err(400, "Invalid comment ID");
        }
        return JsonList(await commentService.ListReactionsAsync(slug, pid, cid, HttpContext.Me().Id, HttpContext.RequestAborted), r => r.ToJson("comment_id"));
    }

    /// <summary>API: thêm cảm xúc vào bình luận.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/reactions/")]
    [IssueErrors("Failed to add reaction")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    [ErrorResponse(IssueError.ReactionExists, 409, "Already reacted")]
    public async Task<IResult> CreateReaction(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string commentId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(commentId, out var cid))
        {
            return Err(400, "Invalid comment ID");
        }
        var b = await Body.ReadAsync(HttpContext);
        var re = b?.Str("reaction");
        if (string.IsNullOrEmpty(re))
        {
            return Err(400, "Invalid request");
        }
        return Results.Json((await commentService.AddReactionAsync(slug, pid, cid, HttpContext.Me().Id, re, HttpContext.RequestAborted)).ToJson("comment_id"), statusCode: 201);
    }

    /// <summary>API: gỡ cảm xúc khỏi bình luận.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/reactions/{reaction}/")]
    [IssueErrors("Failed to remove reaction")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> DeleteReaction(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string commentId,
        [FromRoute] string reaction
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(commentId, out var cid))
        {
            return Err(400, "Invalid comment ID");
        }
        if (reaction == "")
        {
            return Err(400, "Reaction is required");
        }
        await commentService.RemoveReactionAsync(slug, pid, cid, HttpContext.Me().Id, reaction, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
