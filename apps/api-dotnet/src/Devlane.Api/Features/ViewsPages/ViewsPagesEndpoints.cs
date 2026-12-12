using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Features.Projects;
using Devlane.Api.Http;

namespace Devlane.Api.Features.ViewsPages;

public sealed class ViewsPagesFeature : IFeature
{
    public void Register(IServiceCollection s, Config.AppConfig cfg)
    {
        s.AddSingleton<ViewsPagesStore>();
        s.AddSingleton<ViewsPagesService>();
    }

    private static IResult Err(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);
    private const string RequiredName = "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag";
    private static IResult BadJson() => Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);

    private static async Task<IResult> Run(ILogger log, Func<Task<IResult>> f, string fail, bool projectNotFound404 = false)
    {
        try { return await f(); }
        catch (BadBody b) { return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400); }
        catch (VpException e)
        {
            switch (e.Code)
            {
                case VpError.Forbidden:
                case VpError.ViewNotFound:
                case VpError.PageNotFound: return Err(404, "Not found");
                case VpError.ProjectNotFound: return projectNotFound404 ? Err(404, "Not found") : Err(500, fail);
                case VpError.PageReadOnly: return Err(403, "No permission to edit this page");
                case VpError.PageLocked: return Err(409, "Page is locked");
                case VpError.PageArchived: return Err(409, "Page is archived");
                case VpError.PageNotArchived: return Err(409, "Page must be archived before deletion");
                case VpError.PageBadParent: return Err(400, "Invalid parent page");
                case VpError.PageBadRequest: return Err(400, "Invalid request");
                case VpError.PageSameProject: return Err(400, "Page is already in that project");
                case VpError.PageMoveConflict: return Err(409, "The page changed while moving. Try again.");
                default: return Err(500, fail);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "viewspages: {Fail}", fail);
            return Err(500, fail);
        }
    }

    private static IResult List<T>(IEnumerable<T> xs, Func<T, Dictionary<string, object?>> f) => Results.Ok(xs.Select(f).ToList());

    private static Guid? OptGuid(Body b, string key)
    {
        var s = b.Str(key);
        if (s is null) return null;
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", $"invalid UUID for field {key}");
    }

    private static JsonObject? Lenient(Body b, string k) { try { return b.Obj(k); } catch (BadBody) { return null; } }

    private static Guid? QueryGuid(HttpContext c, string k) => Guid.TryParse(c.Request.Query[k].ToString(), out var g) ? g : null;

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // ---------- saved issue views ----------
        api.MapGet("/workspaces/{slug}/views/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            List(await s.ListViewsAsync(slug, QueryGuid(c, "project_id"), c.Me().Id, c.RequestAborted), v => v.ToJson()), "Failed to list views"));

        api.MapPost("/workspaces/{slug}/views/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var name = b.Str("name");
            var desc = b.Str("description") ?? "";
            var pid = OptGuid(b, "project_id");
            var q = b.Obj("query"); var f = b.Obj("filters"); var df = b.Obj("display_filters"); var dp = b.Obj("display_properties");
            if (string.IsNullOrEmpty(name)) return Results.Json(new { error = "Invalid request", detail = RequiredName }, statusCode: 400);
            var v = await s.CreateViewAsync(slug, pid, c.Me().Id, name, desc, q, f, df, dp, c.RequestAborted);
            return Results.Json(v.ToJson(), statusCode: 201);
        }, "Failed to create view", true));

        api.MapGet("/workspaces/{slug}/views/favorites/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            List(await s.ListFavoriteViewsAsync(slug, c.Me().Id, c.RequestAborted), v => v.ToJson()), "Failed to list favorite views"));

        api.MapGet("/workspaces/{slug}/views/{viewId}/", (string slug, string viewId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            !Guid.TryParse(viewId, out var id) ? Err(400, "Invalid view ID")
            : Results.Ok((await s.GetViewAsync(slug, id, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get view"));

        api.MapPatch("/workspaces/{slug}/views/{viewId}/", (string slug, string viewId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(viewId, out var id)) return Err(400, "Invalid view ID");
            var b = await Body.ReadAsync(c);
            string name = "", desc = "";
            JsonObject? q = null, f = null, df = null, dp = null;
            if (b is not null)
            {
                name = b.TryStr("name") ?? ""; desc = b.TryStr("description") ?? "";
                q = Lenient(b, "query"); f = Lenient(b, "filters"); df = Lenient(b, "display_filters"); dp = Lenient(b, "display_properties");
            }
            return Results.Ok((await s.UpdateViewAsync(slug, id, c.Me().Id, name, desc, q, f, df, dp, c.RequestAborted)).ToJson());
        }, "Failed to update view"));

        api.MapDelete("/workspaces/{slug}/views/{viewId}/", (string slug, string viewId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(viewId, out var id)) return Err(400, "Invalid view ID");
            await s.DeleteViewAsync(slug, id, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete view"));

        foreach (var suffix in new[] { "favorite/" }) // ASP.NET routing treats "favorite" and "favorite/" as the same template
        {
            var path = "/workspaces/{slug}/views/{viewId}/" + suffix;
            api.MapGet(path, (HttpContext c) =>
            {
                c.Response.Headers["Allow"] = "POST, DELETE";
                return Results.Json(new
                {
                    error = "Method not allowed",
                    detail = "Use POST (while signed in) to favorite this view or DELETE to unfavorite it. Opening this URL in a tab sends GET, which does not change favorites.",
                }, statusCode: 405);
            });
            api.MapPost(path, (string slug, string viewId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            {
                if (!Guid.TryParse(viewId, out var id)) return Err(400, "Invalid view ID");
                await s.SetViewFavoriteAsync(slug, id, c.Me().Id, true, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to favorite view"));
            api.MapDelete(path, (string slug, string viewId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            {
                if (!Guid.TryParse(viewId, out var id)) return Err(400, "Invalid view ID");
                await s.SetViewFavoriteAsync(slug, id, c.Me().Id, false, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to remove favorite"));
        }

        // ---------- pages ----------
        api.MapGet("/workspaces/{slug}/pages/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            var q = c.Request.Query;
            var opts = new ListPagesOpts { Search = q["search"].ToString() };
            var arch = q["archived"].ToString();
            if (arch == "true") opts.Archived = true; else if (arch == "false") opts.Archived = false;
            if (q["parent_id"].ToString() != "") opts.ParentId = QueryGuid(c, "parent_id");
            else if (q["only_roots"].ToString() == "true") opts.OnlyRoots = true;
            if (q["owned_by_me"].ToString() == "true") opts.OwnerId = c.Me().Id;
            return List(await s.ListPagesAsync(slug, QueryGuid(c, "project_id"), c.Me().Id, opts, c.RequestAborted), p => p.ToJson());
        }, "Failed to list pages", true));

        api.MapPost("/workspaces/{slug}/pages/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var name = b.Str("name") ?? ""; var html = b.Str("description_html") ?? "";
            var pid = OptGuid(b, "project_id"); var par = OptGuid(b, "parent_id"); var access = b.Short("access") ?? 0;
            var p = await s.CreatePageAsync(slug, pid, c.Me().Id, name, html, access, par, c.RequestAborted);
            return Results.Json(p.ToJson(), statusCode: 201);
        }, "Failed to create page", true));

        api.MapGet("/workspaces/{slug}/pages/favorites/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            Results.Ok(await s.ListFavoritePageIdsAsync(slug, c.Me().Id, c.RequestAborted)), "Failed to list favorites", true));

        api.MapGet("/workspaces/{slug}/pages/{pageId}/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
            : Results.Ok((await s.GetPageAsync(slug, id, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get page", true));

        api.MapPatch("/workspaces/{slug}/pages/{pageId}/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var m = new PageMetaUpdate { Name = b.Str("name"), Access = b.Short("access"), ParentId = OptGuid(b, "parent_id"), ClearParent = b.Bool("clear_parent") ?? false };
            if (b.Root.TryGetProperty("logo_props", out var lp))
            {
                m.SetLogoProps = true;
                if (lp.ValueKind != JsonValueKind.Null)
                {
                    if (lp.ValueKind != JsonValueKind.Object)
                        return Results.Json(new { error = "Invalid logo_props", detail = "json: cannot unmarshal into Go value of type model.JSONMap" }, statusCode: 400);
                    m.LogoProps = lp.GetRawText();
                }
            }
            return Results.Ok((await s.UpdateMetaAsync(slug, id, c.Me().Id, m, c.RequestAborted)).ToJson());
        }, "Failed to update page", true));

        api.MapDelete("/workspaces/{slug}/pages/{pageId}/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
            await s.DeletePageAsync(slug, id, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete page", true));

        api.MapGet("/workspaces/{slug}/pages/{pageId}/children/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
            : List(await s.ListChildrenAsync(slug, id, c.Me().Id, c.RequestAborted), p => p.ToJson()), "Failed to list sub-pages", true));

        api.MapPatch("/workspaces/{slug}/pages/{pageId}/content/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var html = b.Str("description_html");
            if (html is null)
                return Results.Json(new { error = "Invalid request", detail = "Key: 'DescriptionHTML' Error:Field validation for 'DescriptionHTML' failed on the 'required' tag" }, statusCode: 400);
            return Results.Ok((await s.UpdateContentAsync(slug, id, c.Me().Id, html, c.RequestAborted)).ToJson());
        }, "Failed to save", true));

        foreach (var (verbIsPost, lockIt) in new[] { (true, true), (false, false) })
        {
            Delegate lockH = (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            {
                if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
                await s.SetLockAsync(slug, id, c.Me().Id, lockIt, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to update lock", true);
            Delegate archH = (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            {
                if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
                await s.SetArchiveAsync(slug, id, c.Me().Id, lockIt, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to update archive", true);
            Delegate favH = (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            {
                if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
                await s.SetPageFavoriteAsync(slug, id, c.Me().Id, lockIt, c.RequestAborted);
                return Results.NoContent();
            }, lockIt ? "Failed to favorite page" : "Failed to unfavorite page", true);
            if (verbIsPost)
            {
                api.MapPost("/workspaces/{slug}/pages/{pageId}/lock/", lockH);
                api.MapPost("/workspaces/{slug}/pages/{pageId}/archive/", archH);
                api.MapPost("/workspaces/{slug}/pages/{pageId}/favorite/", favH);
            }
            else
            {
                api.MapDelete("/workspaces/{slug}/pages/{pageId}/lock/", lockH);
                api.MapDelete("/workspaces/{slug}/pages/{pageId}/archive/", archH);
                api.MapDelete("/workspaces/{slug}/pages/{pageId}/favorite/", favH);
            }
        }

        api.MapPost("/workspaces/{slug}/pages/{pageId}/duplicate/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
            return Results.Json((await s.DuplicateAsync(slug, id, c.Me().Id, c.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to duplicate page", true));

        api.MapPost("/workspaces/{slug}/pages/{pageId}/move/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(pageId, out var id)) return Err(400, "Invalid page ID");
            var b = await Body.ReadAsync(c);
            string? t = null;
            try { t = b?.Str("target_project_id"); } catch (BadBody) { /* treated as missing */ }
            if (string.IsNullOrEmpty(t)) return Err(400, "target_project_id is required");
            if (!Guid.TryParse(t, out var target)) return Err(400, "Invalid target project ID");
            return Results.Ok((await s.MoveAsync(slug, id, c.Me().Id, target, c.RequestAborted)).ToJson());
        }, "Failed to move page", true));

        api.MapGet("/workspaces/{slug}/pages/{pageId}/versions/", (string slug, string pageId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
            : List(await s.ListVersionsAsync(slug, id, c.Me().Id, c.RequestAborted), v => v.ToJson()), "Failed to list versions", true));

        api.MapGet("/workspaces/{slug}/pages/{pageId}/versions/{versionId}/", (string slug, string pageId, string versionId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
            : !Guid.TryParse(versionId, out var vid) ? Err(400, "Invalid version ID")
            : Results.Ok((await s.GetVersionAsync(slug, id, vid, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get version", true));

        api.MapPost("/workspaces/{slug}/pages/{pageId}/versions/{versionId}/restore/", (string slug, string pageId, string versionId, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            !Guid.TryParse(pageId, out var id) ? Err(400, "Invalid page ID")
            : !Guid.TryParse(versionId, out var vid) ? Err(400, "Invalid version ID")
            : Results.Ok((await s.RestoreVersionAsync(slug, id, vid, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to restore version", true));

        // ---------- stickies ----------
        api.MapGet("/workspaces/{slug}/stickies/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            List(await s.ListStickiesAsync(slug, c.Me().Id, c.RequestAborted), x => x.ToJson()), "Failed to list stickies"));

        api.MapPost("/workspaces/{slug}/stickies/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var x = await s.CreateStickyAsync(slug, c.Me().Id, b.Str("name") ?? "", b.Str("description") ?? "", b.Str("color") ?? "", c.RequestAborted);
            return Results.Json(x.ToJson(), statusCode: 201);
        }, "Failed to create sticky"));

        api.MapPatch("/workspaces/{slug}/stickies/{id}/", (string slug, string id, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(id, out var sid)) return Err(400, "Invalid sticky id");
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var x = await s.UpdateStickyAsync(slug, sid, c.Me().Id, b.Str("name") ?? "", b.Str("description") ?? "", b.Str("color") ?? "", c.RequestAborted);
            return Results.Ok(x.ToJson());
        }, "Failed to update sticky"));

        api.MapDelete("/workspaces/{slug}/stickies/{id}/", (string slug, string id, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(id, out var sid)) return Err(400, "Invalid sticky id");
            await s.DeleteStickyAsync(slug, sid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete sticky"));

        // ---------- quick links ----------
        api.MapGet("/workspaces/{slug}/quick-links/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
            List(await s.ListLinksAsync(slug, c.Me().Id, c.RequestAborted), x => x.ToJson()), "Failed to list quick links"));

        api.MapPost("/workspaces/{slug}/quick-links/", (string slug, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var title = b.Str("title") ?? ""; var url = b.Str("url"); var pid = OptGuid(b, "project_id");
            if (string.IsNullOrEmpty(url))
                return Results.Json(new { error = "Invalid request", detail = "Key: 'URL' Error:Field validation for 'URL' failed on the 'required' tag" }, statusCode: 400);
            var x = await s.CreateLinkAsync(slug, c.Me().Id, title, url, pid, c.RequestAborted);
            return Results.Json(x.ToJson(), statusCode: 201);
        }, "Failed to create quick link"));

        api.MapPatch("/workspaces/{slug}/quick-links/{id}/", (string slug, string id, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(id, out var lid)) return Err(400, "Invalid link id");
            var b = await Body.ReadAsync(c);
            if (b is null) return BadJson();
            var x = await s.UpdateLinkAsync(slug, lid, c.Me().Id, b.Str("title") ?? "", b.Str("url") ?? "", c.RequestAborted);
            return Results.Ok(x.ToJson());
        }, "Failed to update quick link"));

        api.MapDelete("/workspaces/{slug}/quick-links/{id}/", (string slug, string id, ViewsPagesService s, HttpContext c, ILogger<ViewsPagesFeature> log) => Run(log, async () =>
        {
            if (!Guid.TryParse(id, out var lid)) return Err(400, "Invalid link id");
            await s.DeleteLinkAsync(slug, lid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete quick link"));
    }
}
