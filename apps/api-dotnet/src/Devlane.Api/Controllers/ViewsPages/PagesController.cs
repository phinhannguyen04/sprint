using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.ViewsPages;
using Devlane.Api.Errors;
using Devlane.Application.Users;
using Devlane.Application.ViewsPages;
using Devlane.Domain.Users;
using Devlane.Domain.ViewsPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.ViewsPages;

[ApiController]
[Authorize]
public sealed class PagesController(
    ViewsPagesService viewsPagesService
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê trang của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/pages/")]
    [ViewPageErrors("Failed to list pages", ProjectNotFoundAs404 = true)]
    public async Task<IResult> ListPages([FromRoute] string slug)
    {
        var q = Request.Query;
        var opts = new ListPagesOpts { Search = q["search"].ToString() };
        var arch = q["archived"].ToString();
        if (arch == "true")
        {
            opts.Archived = true;
        }
        else if (arch == "false")
        {
            opts.Archived = false;
        }
        if (q["parent_id"].ToString() != "")
        {
            opts.ParentId = QueryGuid(HttpContext, "parent_id");
        }
        else if (q["only_roots"].ToString() == "true")
        {
            opts.OnlyRoots = true;
        }
        if (q["owned_by_me"].ToString() == "true")
        {
            opts.OwnerId = HttpContext.Me().Id;
        }
        return List(await viewsPagesService.ListPagesAsync(slug, QueryGuid(HttpContext, "project_id"), HttpContext.Me().Id, opts, HttpContext.RequestAborted), p => p.ToResponse());
    }

    /// <summary>API: tạo trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/")]
    [ViewPageErrors("Failed to create page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> CreatePage([FromRoute] string slug, [JsonBody] CreatePageRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var pid = OptGuid(b.ProjectId, "project_id");
        var parent = OptGuid(b.ParentId, "parent_id");
        var p = await viewsPagesService.CreatePageAsync(slug, pid, HttpContext.Me().Id, b.Name ?? "", b.DescriptionHtml ?? "", b.Access ?? 0, parent, HttpContext.RequestAborted);
        return Results.Json(p.ToResponse(), statusCode: 201);
    }

    /// <summary>API: liệt kê các trang được yêu thích.</summary>
    [HttpGet("api/workspaces/{slug}/pages/favorites/")]
    [ViewPageErrors("Failed to list favorites", ProjectNotFoundAs404 = true)]
    public async Task<IResult> ListFavoritePages([FromRoute] string slug) =>
        Results.Ok(await viewsPagesService.ListFavoritePageIdsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: lấy một trang.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/")]
    [ViewPageErrors("Failed to get page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> GetPage([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId) =>
        Results.Ok((await viewsPagesService.GetPageAsync(slug, pageId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật thông tin trang.</summary>
    [HttpPatch("api/workspaces/{slug}/pages/{pageId}/")]
    [ViewPageErrors("Failed to update page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> UpdatePage([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId, [JsonBody] UpdatePageRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var m = new PageMetaUpdate { Name = b.Name, Access = b.Access, ParentId = OptGuid(b.ParentId, "parent_id"), ClearParent = b.ClearParent ?? false };
        if (b.LogoProps.ValueKind != JsonValueKind.Undefined)
        {
            m.SetLogoProps = true;
            if (b.LogoProps.ValueKind != JsonValueKind.Null)
            {
                if (b.LogoProps.ValueKind != JsonValueKind.Object)
                {
                    return Results.Json(new { error = "Invalid logo_props", detail = "logo_props must be an object" }, statusCode: 400);
                }
                m.LogoProps = b.LogoProps.GetRawText();
            }
        }
        return Results.Ok((await viewsPagesService.UpdateMetaAsync(slug, pageId, HttpContext.Me().Id, m, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá trang.</summary>
    [HttpDelete("api/workspaces/{slug}/pages/{pageId}/")]
    [ViewPageErrors("Failed to delete page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> DeletePage([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId)
    {
        await viewsPagesService.DeletePageAsync(slug, pageId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê trang con.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/children/")]
    [ViewPageErrors("Failed to list sub-pages", ProjectNotFoundAs404 = true)]
    public async Task<IResult> GetChildren([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId) =>
        List(await viewsPagesService.ListChildrenAsync(slug, pageId, HttpContext.Me().Id, HttpContext.RequestAborted), p => p.ToResponse());

    /// <summary>API: cập nhật nội dung trang.</summary>
    [HttpPatch("api/workspaces/{slug}/pages/{pageId}/content/")]
    [ViewPageErrors("Failed to save", ProjectNotFoundAs404 = true)]
    public async Task<IResult> UpdateContent([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId, [JsonBody] UpdatePageContentRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        if (b.DescriptionHtml is null)
        {
            return Results.Json(new { error = "Invalid request", detail = "description_html is required" }, statusCode: 400);
        }
        return Results.Ok((await viewsPagesService.UpdateContentAsync(slug, pageId, HttpContext.Me().Id, b.DescriptionHtml, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: khoá hoặc mở khoá trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/lock/")]
    [HttpDelete("api/workspaces/{slug}/pages/{pageId}/lock/")]
    [ViewPageErrors("Failed to update lock", ProjectNotFoundAs404 = true)]
    public async Task<IResult> SetLock([FromRoute] string slug, [FromRoute] string pageId)
    {
        var lockIt = HttpMethods.IsPost(Request.Method);
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        await viewsPagesService.SetLockAsync(slug, id, HttpContext.Me().Id, lockIt, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lưu trữ hoặc bỏ lưu trữ trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/archive/")]
    [HttpDelete("api/workspaces/{slug}/pages/{pageId}/archive/")]
    [ViewPageErrors("Failed to update archive", ProjectNotFoundAs404 = true)]
    public async Task<IResult> SetArchive([FromRoute] string slug, [FromRoute] string pageId)
    {
        var lockIt = HttpMethods.IsPost(Request.Method);
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        await viewsPagesService.SetArchiveAsync(slug, id, HttpContext.Me().Id, lockIt, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: thêm hoặc gỡ trang khỏi mục yêu thích.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/favorite/")]
    [HttpDelete("api/workspaces/{slug}/pages/{pageId}/favorite/")]
    [ViewPageErrors("Failed to favorite page", DeleteFailure = "Failed to unfavorite page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> SetFavorite([FromRoute] string slug, [FromRoute] string pageId)
    {
        var lockIt = HttpMethods.IsPost(Request.Method);
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        await viewsPagesService.SetPageFavoriteAsync(slug, id, HttpContext.Me().Id, lockIt, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: nhân bản trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/duplicate/")]
    [ViewPageErrors("Failed to duplicate page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> Duplicate([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId)
    {
        return Results.Json((await viewsPagesService.DuplicateAsync(slug, pageId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: chuyển trang sang project khác.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/move/")]
    [ViewPageErrors("Failed to move page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> Move([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId, [JsonBody] MovePageRequest? b)
    {
        if (string.IsNullOrEmpty(b?.TargetProjectId))
        {
            return Err(400, "target_project_id is required");
        }
        if (!Guid.TryParse(b.TargetProjectId, out var target))
        {
            return Err(400, "Invalid target project ID");
        }
        return Results.Ok((await viewsPagesService.MoveAsync(slug, pageId, HttpContext.Me().Id, target, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: liệt kê phiên bản của trang.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/versions/")]
    [ViewPageErrors("Failed to list versions", ProjectNotFoundAs404 = true)]
    public async Task<IResult> ListVersions([FromRoute] string slug, [RouteGuid("Invalid page ID")] Guid pageId) =>
        List(await viewsPagesService.ListVersionsAsync(slug, pageId, HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToResponse());

    /// <summary>API: lấy một phiên bản trang.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/versions/{versionId}/")]
    [ViewPageErrors("Failed to get version", ProjectNotFoundAs404 = true)]
    public async Task<IResult> GetVersion(
        [FromRoute] string slug,
        [RouteGuid("Invalid page ID")] Guid pageId,
        [RouteGuid("Invalid version ID")] Guid versionId
    ) =>
        Results.Ok((await viewsPagesService.GetVersionAsync(slug, pageId, versionId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: khôi phục một phiên bản trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/versions/{versionId}/restore/")]
    [ViewPageErrors("Failed to restore version", ProjectNotFoundAs404 = true)]
    public async Task<IResult> Restore(
        [FromRoute] string slug,
        [RouteGuid("Invalid page ID")] Guid pageId,
        [RouteGuid("Invalid version ID")] Guid versionId
    ) =>
        Results.Ok((await viewsPagesService.RestoreVersionAsync(slug, pageId, versionId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
}
