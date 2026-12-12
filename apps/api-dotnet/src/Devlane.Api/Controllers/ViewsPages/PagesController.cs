using Devlane.Api.Errors;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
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
        return List(await viewsPagesService.ListPagesAsync(slug, QueryGuid(HttpContext, "project_id"), HttpContext.Me().Id, opts, HttpContext.RequestAborted), p => p.ToJson());
    }

    /// <summary>API: tạo trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/")]
    [ViewPageErrors("Failed to create page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> CreatePage([FromRoute] string slug)
    {
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return BadJson();
        }
        var name = b.Str("name") ?? "";
        var html = b.Str("description_html") ?? "";
        var pid = OptGuid(b, "project_id");
        var par = OptGuid(b, "parent_id");
        var access = b.Short("access") ?? 0;
        var p = await viewsPagesService.CreatePageAsync(slug, pid, HttpContext.Me().Id, name, html, access, par, HttpContext.RequestAborted);
        return Results.Json(p.ToJson(), statusCode: 201);
    }

    /// <summary>API: liệt kê các trang được yêu thích.</summary>
    [HttpGet("api/workspaces/{slug}/pages/favorites/")]
    [ViewPageErrors("Failed to list favorites", ProjectNotFoundAs404 = true)]
    public async Task<IResult> ListFavoritePages([FromRoute] string slug) =>
        Results.Ok(await viewsPagesService.ListFavoritePageIdsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: lấy một trang.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/")]
    [ViewPageErrors("Failed to get page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> GetPage([FromRoute] string slug, [FromRoute] string pageId) =>
        !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
        : Results.Ok((await viewsPagesService.GetPageAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());

    /// <summary>API: cập nhật thông tin trang.</summary>
    [HttpPatch("api/workspaces/{slug}/pages/{pageId}/")]
    [ViewPageErrors("Failed to update page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> UpdatePage([FromRoute] string slug, [FromRoute] string pageId)
    {
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return BadJson();
        }
        var m = new PageMetaUpdate { Name = b.Str("name"), Access = b.Short("access"), ParentId = OptGuid(b, "parent_id"), ClearParent = b.Bool("clear_parent") ?? false };
        if (b.Root.TryGetProperty("logo_props", out var lp))
        {
            m.SetLogoProps = true;
            if (lp.ValueKind != JsonValueKind.Null)
            {
                if (lp.ValueKind != JsonValueKind.Object)
                {
                    return Results.Json(new { error = "Invalid logo_props", detail = "json: cannot unmarshal into Go value of type model.JSONMap" }, statusCode: 400);
                }
                m.LogoProps = lp.GetRawText();
            }
        }
        return Results.Ok((await viewsPagesService.UpdateMetaAsync(slug, id, HttpContext.Me().Id, m, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: xoá trang.</summary>
    [HttpDelete("api/workspaces/{slug}/pages/{pageId}/")]
    [ViewPageErrors("Failed to delete page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> DeletePage([FromRoute] string slug, [FromRoute] string pageId)
    {
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        await viewsPagesService.DeletePageAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê trang con.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/children/")]
    [ViewPageErrors("Failed to list sub-pages", ProjectNotFoundAs404 = true)]
    public async Task<IResult> GetChildren([FromRoute] string slug, [FromRoute] string pageId) =>
        !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
        : List(await viewsPagesService.ListChildrenAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted), p => p.ToJson());

    /// <summary>API: cập nhật nội dung trang.</summary>
    [HttpPatch("api/workspaces/{slug}/pages/{pageId}/content/")]
    [ViewPageErrors("Failed to save", ProjectNotFoundAs404 = true)]
    public async Task<IResult> UpdateContent([FromRoute] string slug, [FromRoute] string pageId)
    {
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return BadJson();
        }
        var html = b.Str("description_html");
        if (html is null)
        {
            return Results.Json(new { error = "Invalid request", detail = "Key: 'DescriptionHTML' Error:Field validation for 'DescriptionHTML' failed on the 'required' tag" }, statusCode: 400);
        }
        return Results.Ok((await viewsPagesService.UpdateContentAsync(slug, id, HttpContext.Me().Id, html, HttpContext.RequestAborted)).ToJson());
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
    public async Task<IResult> Duplicate([FromRoute] string slug, [FromRoute] string pageId)
    {
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        return Results.Json((await viewsPagesService.DuplicateAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
    }

    /// <summary>API: chuyển trang sang project khác.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/move/")]
    [ViewPageErrors("Failed to move page", ProjectNotFoundAs404 = true)]
    public async Task<IResult> Move([FromRoute] string slug, [FromRoute] string pageId)
    {
        if (!Guid.TryParse(pageId, out var id))
        {
            return Err(400, "Invalid page ID");
        }
        var b = await Body.ReadAsync(HttpContext);
        string? t = null;
        try
        {
            t = b?.Str("target_project_id");
        }
        catch (BadBody) { /* treated as missing */ }
        if (string.IsNullOrEmpty(t))
        {
            return Err(400, "target_project_id is required");
        }
        if (!Guid.TryParse(t, out var target))
        {
            return Err(400, "Invalid target project ID");
        }
        return Results.Ok((await viewsPagesService.MoveAsync(slug, id, HttpContext.Me().Id, target, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: liệt kê phiên bản của trang.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/versions/")]
    [ViewPageErrors("Failed to list versions", ProjectNotFoundAs404 = true)]
    public async Task<IResult> ListVersions([FromRoute] string slug, [FromRoute] string pageId) =>
        !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
        : List(await viewsPagesService.ListVersionsAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToJson());

    /// <summary>API: lấy một phiên bản trang.</summary>
    [HttpGet("api/workspaces/{slug}/pages/{pageId}/versions/{versionId}/")]
    [ViewPageErrors("Failed to get version", ProjectNotFoundAs404 = true)]
    public async Task<IResult> GetVersion(
        [FromRoute] string slug,
        [FromRoute] string pageId,
        [FromRoute] string versionId
    ) =>
        !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
        : !Guid.TryParse(versionId, out var vid) ? Err(400, "Invalid version ID")
        : Results.Ok((await viewsPagesService.GetVersionAsync(slug, id, vid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());

    /// <summary>API: khôi phục một phiên bản trang.</summary>
    [HttpPost("api/workspaces/{slug}/pages/{pageId}/versions/{versionId}/restore/")]
    [ViewPageErrors("Failed to restore version", ProjectNotFoundAs404 = true)]
    public async Task<IResult> Restore(
        [FromRoute] string slug,
        [FromRoute] string pageId,
        [FromRoute] string versionId
    ) =>
        !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
        : !Guid.TryParse(versionId, out var vid) ? Err(400, "Invalid version ID")
        : Results.Ok((await viewsPagesService.RestoreVersionAsync(slug, id, vid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
}
