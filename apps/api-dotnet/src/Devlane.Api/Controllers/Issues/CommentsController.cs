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
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        JsonList(await commentService.ListAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToResponse());

    /// <summary>API: tạo bình luận.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/")]
    [IssueErrors("Failed to create comment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> CreateComment(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] CreateCommentRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.Comment))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("comment"));
        }
        return Results.Json((await commentService.CreateAsync(slug, projectId, pk, HttpContext.Me().Id, b.Comment, b.Access ?? "", HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: sửa bình luận.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/")]
    [IssueErrors("Failed to update comment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> UpdateComment(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid comment ID")] Guid commentId,
        [JsonBody] UpdateCommentRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.Comment))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("comment"));
        }
        return Results.Ok((await commentService.UpdateAsync(slug, projectId, commentId, HttpContext.Me().Id, b.Comment, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá bình luận.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/")]
    [IssueErrors("Failed to delete comment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> DeleteComment(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid comment ID")] Guid commentId
    )
    {
        await commentService.DeleteAsync(slug, projectId, commentId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê cảm xúc của bình luận.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/reactions/")]
    [IssueErrors("Failed to list reactions")]
    public async Task<IResult> ListReactions(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid comment ID")] Guid commentId
    )
    {
        return JsonList(await commentService.ListReactionsAsync(slug, projectId, commentId, HttpContext.Me().Id, HttpContext.RequestAborted), r => r.ToResponse("comment_id"));
    }

    /// <summary>API: thêm cảm xúc vào bình luận.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/reactions/")]
    [IssueErrors("Failed to add reaction")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    [ErrorResponse(IssueError.ReactionExists, 409, "Already reacted")]
    public async Task<IResult> CreateReaction(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid comment ID")] Guid commentId,
        [JsonBody] ReactionRequest? b
    )
    {
        if (string.IsNullOrEmpty(b?.Reaction))
        {
            return Err(400, "Invalid request");
        }
        return Results.Json((await commentService.AddReactionAsync(slug, projectId, commentId, HttpContext.Me().Id, b.Reaction, HttpContext.RequestAborted)).ToResponse("comment_id"), statusCode: 201);
    }

    /// <summary>API: gỡ cảm xúc khỏi bình luận.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/comments/{commentId}/reactions/{reaction}/")]
    [IssueErrors("Failed to remove reaction")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.CommentNotFound, 404, "Not found")]
    public async Task<IResult> DeleteReaction(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid comment ID")] Guid commentId,
        [FromRoute] string reaction
    )
    {
        if (reaction == "")
        {
            return Err(400, "Reaction is required");
        }
        await commentService.RemoveReactionAsync(slug, projectId, commentId, HttpContext.Me().Id, reaction, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
