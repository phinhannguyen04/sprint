using System.Text;
using System.Text.Json.Nodes;
using Devlane.Api.Features.Projects;
using Devlane.Api.Services;

namespace Devlane.Api.Features.ViewsPages;

public enum VpError
{
    /// <summary>Workspace missing/not a member, or secret project hidden (Go ErrProjectForbidden / ErrWorkspaceForbidden): 404.</summary>
    Forbidden,
    /// <summary>Project not in workspace (Go ErrProjectNotFound).</summary>
    ProjectNotFound,
    ViewNotFound, PageNotFound, PageLocked, PageArchived, PageReadOnly, PageNotArchived, PageBadParent, PageBadRequest, PageSameProject, PageMoveConflict,
    /// <summary>Sticky / quick link row missing: Go surfaced the raw gorm error, i.e. a 500.</summary>
    RowMissing,
}

public sealed class VpException(VpError code) : Exception(code.ToString()) { public VpError Code { get; } = code; }

public sealed class PageMetaUpdate
{
    public string? Name;
    public short? Access;
    public Guid? ParentId;
    public bool ClearParent;
    public string? LogoProps;
    public bool SetLogoProps;
}

/// <summary>Port of IssueViewService, PageService, StickyService and WorkspaceLinkService.</summary>
public sealed class ViewsPagesService(ViewsPagesStore st, WorkspaceService wss, ProjectService projects, FavoriteStore favs)
{
    // ---------- guards ----------
    private async Task<Guid> WorkspaceAccessAsync(string slug, Guid userId, CancellationToken ct)
    {
        try { return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id; }
        catch (WorkspaceException) { throw new VpException(VpError.Forbidden); }
    }

    private async Task ProjectAccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        try { await projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true); }
        catch (ProjectException e) { throw new VpException(e.Code == ProjectError.Forbidden ? VpError.Forbidden : VpError.ProjectNotFound); }
    }

    // ================= issue views =================
    public async Task<IReadOnlyList<IssueView>> ListViewsAsync(string slug, Guid? projectId, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        if (projectId is { } pid) await ProjectAccessAsync(slug, pid, userId, ct);
        var list = await st.ListViewsAsync(ws, projectId, ct);
        if (list.Count > 0)
        {
            var fav = (await favs.ListEntityIdsByUserAsync(userId, FavoriteStore.TypeIssueView, ws, ct)).ToHashSet();
            foreach (var v in list) if (fav.Contains(v.Id)) v.IsFavorite = true;
        }
        return list;
    }

    public async Task<IReadOnlyList<IssueView>> ListFavoriteViewsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var list = await st.ListFavoritedViewsAsync(ws, userId, ct);
        foreach (var v in list) v.IsFavorite = true;
        return list;
    }

    public async Task<IssueView> CreateViewAsync(string slug, Guid? projectId, Guid userId, string name, string description,
        JsonObject? query, JsonObject? filters, JsonObject? displayFilters, JsonObject? displayProperties, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        if (projectId is { } pid) await ProjectAccessAsync(slug, pid, userId, ct);
        var v = new IssueView
        {
            Name = name, Description = description, Query = (query ?? new JsonObject()).ToJsonString(), Filters = (filters ?? new JsonObject()).ToJsonString(),
            DisplayFilters = (displayFilters ?? new JsonObject()).ToJsonString(), DisplayProperties = (displayProperties ?? new JsonObject()).ToJsonString(),
            RichFilters = "{}", AccessLevel = 1, OwnedById = userId, WorkspaceId = ws, ProjectId = projectId,
        };
        await st.InsertViewAsync(v, ct);
        return v;
    }

    private async Task<IssueView> ViewInWorkspaceAsync(Guid ws, Guid viewId, CancellationToken ct)
    {
        var v = await st.GetViewAsync(viewId, ct) ?? throw new VpException(VpError.ViewNotFound);
        if (v.WorkspaceId != ws) throw new VpException(VpError.ViewNotFound);
        return v;
    }

    public async Task<IssueView> GetViewAsync(string slug, Guid viewId, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var v = await ViewInWorkspaceAsync(ws, viewId, ct);
        v.IsFavorite = await favs.IsFavoritedAsync(userId, FavoriteStore.TypeIssueView, viewId, ct);
        return v;
    }

    public async Task<IssueView> UpdateViewAsync(string slug, Guid viewId, Guid userId, string name, string description,
        JsonObject? query, JsonObject? filters, JsonObject? displayFilters, JsonObject? displayProperties, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var v = await st.GetViewAsync(viewId, ct) ?? throw new VpException(VpError.ViewNotFound);
        if (v.OwnedById != userId) throw new VpException(VpError.ViewNotFound);
        if (name != "") v.Name = name;
        if (description != "") v.Description = description;
        if (query is not null) v.Query = query.ToJsonString();
        if (filters is not null) v.Filters = filters.ToJsonString();
        if (displayFilters is not null) v.DisplayFilters = displayFilters.ToJsonString();
        if (displayProperties is not null) v.DisplayProperties = displayProperties.ToJsonString();
        await st.UpdateViewAsync(v, ct);
        return v;
    }

    public async Task DeleteViewAsync(string slug, Guid viewId, Guid userId, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var v = await st.GetViewAsync(viewId, ct) ?? throw new VpException(VpError.ViewNotFound);
        if (v.OwnedById != userId) throw new VpException(VpError.ViewNotFound);
        await st.DeleteViewAsync(viewId, ct);
    }

    public async Task SetViewFavoriteAsync(string slug, Guid viewId, Guid userId, bool add, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var v = await ViewInWorkspaceAsync(ws, viewId, ct);
        if (v.ProjectId is { } pid) await ProjectAccessAsync(slug, pid, userId, ct);
        if (add)
            await favs.AddEntityAsync(new UserFavorite
            {
                Name = "issue_view", Type = "issue_view", EntityType = FavoriteStore.TypeIssueView, EntityIdentifier = viewId,
                WorkspaceId = ws, ProjectId = v.ProjectId, UserId = userId,
            }, ct);
        else await favs.RemoveEntityAsync(userId, FavoriteStore.TypeIssueView, viewId, ct);
    }

    // ================= pages =================
    private static bool CanView(Page p, Guid userId, bool isMember) => isMember && (p.OwnedById == userId || p.AccessLevel == PageAccess.Public);

    private static bool CanEditContent(Page p, Guid userId, bool isMember)
    {
        if (!isMember || p.ArchivedAt is not null) return false;
        if (p.OwnedById == userId) return true;
        if (p.IsLocked) return false;
        return p.AccessLevel == PageAccess.Public;
    }

    private static bool CanEditMeta(Page p, Guid userId, bool isMember) => isMember && p.OwnedById == userId;

    private async Task<Page> LoadAndCheckViewAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        Guid wsId;
        try { wsId = (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id; }
        catch (WorkspaceException) { throw new VpException(VpError.PageNotFound); } // missing workspace / non-member: both 404 "Not found"
        var p = await st.GetPageAsync(pageId, ct) ?? throw new VpException(VpError.PageNotFound);
        if (p.WorkspaceId != wsId || !CanView(p, userId, true)) throw new VpException(VpError.PageNotFound);
        return p;
    }

    private static IReadOnlyList<Page> Visible(IReadOnlyList<Page> pages, Guid userId) =>
        pages.Where(p => !(p.AccessLevel == PageAccess.Private && p.OwnedById != userId)).ToList();

    public async Task<IReadOnlyList<Page>> ListPagesAsync(string slug, Guid? projectId, Guid userId, ListPagesOpts opts, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        IReadOnlyList<Page> pages;
        if (projectId is { } pid)
        {
            await ProjectAccessAsync(slug, pid, userId, ct);
            pages = await st.ListPagesByProjectAsync(pid, opts, ct);
        }
        else pages = await st.ListPagesByWorkspaceAsync(ws, opts, ct);
        return Visible(pages, userId);
    }

    public async Task<IReadOnlyList<Page>> ListChildrenAsync(string slug, Guid parentId, Guid userId, CancellationToken ct)
    {
        var parent = await LoadAndCheckViewAsync(slug, parentId, userId, ct);
        return Visible(await st.ListChildrenAsync(parent.Id, ct), userId);
    }

    public Task<Page> GetPageAsync(string slug, Guid pageId, Guid userId, CancellationToken ct) => LoadAndCheckViewAsync(slug, pageId, userId, ct);

    public async Task<Page> CreatePageAsync(string slug, Guid? projectId, Guid userId, string name, string html, short access, Guid? parentId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        if (projectId is { } pid) await ProjectAccessAsync(slug, pid, userId, ct);
        if (access != PageAccess.Public && access != PageAccess.Private) access = PageAccess.Public;
        if (html == "") html = "<p></p>";
        if (name == "") name = "Untitled page";
        if (parentId is { } par)
        {
            try { await LoadAndCheckViewAsync(slug, par, userId, ct); } catch (VpException) { throw new VpException(VpError.PageBadParent); }
        }
        var p = new Page
        {
            Name = name, DescriptionHtml = html, OwnedById = userId, WorkspaceId = ws, AccessLevel = access, ParentId = parentId, CreatedById = userId, UpdatedById = userId,
        };
        await st.CreatePageAsync(p, projectId is { } x ? [x] : [], userId, ct);
        await TryVersionAsync(p.Id, ws, userId, html, ct);
        return p;
    }

    private async Task TryVersionAsync(Guid pageId, Guid ws, Guid userId, string html, CancellationToken ct)
    {
        try { await st.CreateVersionAsync(new PageVersion { PageId = pageId, WorkspaceId = ws, OwnedById = userId, DescriptionHtml = html, DescriptionStripped = StripHtml(html) }, ct); }
        catch (Exception e) when (e is not OperationCanceledException) { /* best-effort, as in Go */ }
    }

    public async Task<Page> UpdateMetaAsync(string slug, Guid pageId, Guid userId, PageMetaUpdate m, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true)) throw new VpException(VpError.PageReadOnly);
        if (p.ArchivedAt is not null) throw new VpException(VpError.PageArchived);
        if (m.Name is not null) p.Name = m.Name.Trim();
        if (m.Access is { } a)
        {
            if (a != PageAccess.Public && a != PageAccess.Private) throw new VpException(VpError.PageBadRequest);
            p.AccessLevel = a;
        }
        if (m.ClearParent) p.ParentId = null;
        else if (m.ParentId is { } par)
        {
            await ValidateParentAsync(slug, p, par, userId, ct);
            p.ParentId = par;
        }
        if (m.SetLogoProps) p.LogoProps = m.LogoProps;
        p.UpdatedById = userId;
        await st.UpdatePageMetaAsync(p, ct);
        return p;
    }

    private async Task ValidateParentAsync(string slug, Page page, Guid parentId, Guid userId, CancellationToken ct)
    {
        if (parentId == page.Id) throw new VpException(VpError.PageBadParent);
        Page cursor;
        try { cursor = await LoadAndCheckViewAsync(slug, parentId, userId, ct); } catch (VpException) { throw new VpException(VpError.PageBadParent); }
        for (var i = 0; i < 64 && cursor.ParentId is not null; i++)
        {
            if (cursor.ParentId == page.Id) throw new VpException(VpError.PageBadParent);
            var next = await st.GetPageAsync(cursor.ParentId.Value, ct);
            if (next is null) break;
            cursor = next;
        }
    }

    public async Task<Page> MoveAsync(string slug, Guid pageId, Guid userId, Guid targetProjectId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true)) throw new VpException(VpError.PageReadOnly);
        if (p.ArchivedAt is not null) throw new VpException(VpError.PageArchived);
        await ProjectAccessAsync(slug, targetProjectId, userId, ct);
        var projectIds = await st.ListProjectIdsForPageAsync(pageId, ct);
        if (projectIds.Count == 1 && projectIds[0] == targetProjectId) throw new VpException(VpError.PageSameProject);
        var subtree = await st.SubtreePagesAsync(pageId, p.WorkspaceId, ct);
        var ids = new List<Guid>();
        foreach (var s in subtree)
        {
            if (!CanEditMeta(s, userId, true)) throw new VpException(VpError.PageReadOnly);
            ids.Add(s.Id);
        }
        if (!await st.MoveTreeToProjectAsync(pageId, ids, targetProjectId, p.WorkspaceId, userId, ct)) throw new VpException(VpError.PageMoveConflict);
        return await st.GetPageAsync(pageId, ct) ?? throw new VpException(VpError.RowMissing);
    }

    public async Task<Page> UpdateContentAsync(string slug, Guid pageId, Guid userId, string html, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditContent(p, userId, true))
        {
            if (p.ArchivedAt is not null) throw new VpException(VpError.PageArchived);
            if (p.IsLocked) throw new VpException(VpError.PageLocked);
            throw new VpException(VpError.PageReadOnly);
        }
        await st.UpdatePageContentAsync(p.Id, html, userId, ct);
        p.DescriptionHtml = html;
        p.UpdatedById = userId;
        await TryVersionAsync(p.Id, p.WorkspaceId, userId, html, ct);
        return p;
    }

    public async Task SetLockAsync(string slug, Guid pageId, Guid userId, bool lockIt, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true)) throw new VpException(VpError.PageReadOnly);
        await st.SetLockedAsync(p.Id, lockIt, ct);
    }

    public async Task SetArchiveAsync(string slug, Guid pageId, Guid userId, bool archive, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true)) throw new VpException(VpError.PageReadOnly);
        if (archive) await st.ArchiveTreeAsync(p.Id, ct); else await st.UnarchivePageAsync(p.Id, ct);
    }

    public async Task DeletePageAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true)) throw new VpException(VpError.PageReadOnly);
        if (p.ArchivedAt is null) throw new VpException(VpError.PageNotArchived);
        await st.DeletePageAsync(p.Id, ct);
    }

    public async Task<Page> DuplicateAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        var src = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        var dup = new Page
        {
            Name = (src.Name ?? "").Trim() + " (Copy)", DescriptionHtml = src.DescriptionHtml, OwnedById = userId, WorkspaceId = src.WorkspaceId,
            AccessLevel = src.AccessLevel, Color = src.Color, ParentId = src.ParentId, CreatedById = userId, UpdatedById = userId,
        };
        var projectIds = await st.ListProjectIdsForPageAsync(src.Id, ct);
        await st.CreatePageAsync(dup, projectIds, userId, ct);
        await TryVersionAsync(dup.Id, dup.WorkspaceId, userId, dup.DescriptionHtml ?? "", ct);
        return dup;
    }

    public async Task<IReadOnlyList<PageVersion>> ListVersionsAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        return await st.ListVersionsAsync(p.Id, ct);
    }

    public async Task<PageVersion> GetVersionAsync(string slug, Guid pageId, Guid versionId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        var v = await st.GetVersionAsync(versionId, ct);
        if (v is null || v.PageId != p.Id) throw new VpException(VpError.PageNotFound);
        return v;
    }

    public async Task<Page> RestoreVersionAsync(string slug, Guid pageId, Guid versionId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditContent(p, userId, true)) throw new VpException(VpError.PageReadOnly);
        var v = await st.GetVersionAsync(versionId, ct);
        if (v is null || v.PageId != p.Id) throw new VpException(VpError.PageNotFound);
        var html = v.DescriptionHtml ?? "";
        await st.UpdatePageContentAsync(p.Id, html, userId, ct);
        p.DescriptionHtml = html;
        p.UpdatedById = userId;
        await TryVersionAsync(p.Id, p.WorkspaceId, userId, html, ct);
        return p;
    }

    public async Task SetPageFavoriteAsync(string slug, Guid pageId, Guid userId, bool add, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (add)
            await favs.AddEntityAsync(new UserFavorite
            {
                Name = "page", Type = "page", EntityType = FavoriteStore.TypePage, EntityIdentifier = p.Id, WorkspaceId = p.WorkspaceId, UserId = userId,
            }, ct);
        else await favs.RemoveEntityAsync(userId, FavoriteStore.TypePage, p.Id, ct);
    }

    public async Task<IReadOnlyList<Guid>> ListFavoritePageIdsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        return await favs.ListEntityIdsByUserAsync(userId, FavoriteStore.TypePage, ws, ct);
    }

    /// <summary>Plain-text approximation of an HTML body: drop tags, collapse whitespace.</summary>
    public static string StripHtml(string html)
    {
        if (html == "") return "";
        var b = new StringBuilder();
        var inTag = false;
        foreach (var r in html)
        {
            if (r == '<') inTag = true;
            else if (r == '>') inTag = false;
            else if (!inTag) b.Append(r);
        }
        return string.Join(" ", b.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    // ================= stickies =================
    public async Task<IReadOnlyList<Sticky>> ListStickiesAsync(string slug, Guid userId, CancellationToken ct) =>
        await st.ListStickiesAsync(await WorkspaceAccessAsync(slug, userId, ct), userId, ct);

    public async Task<Sticky> CreateStickyAsync(string slug, Guid userId, string name, string description, string color, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var s = new Sticky { Name = name == "" ? "Untitled" : name, Description = description, Color = color == "" ? "#0d0d0d" : color, WorkspaceId = ws, OwnerId = userId };
        await st.InsertStickyAsync(s, ct);
        return s;
    }

    public async Task<Sticky> UpdateStickyAsync(string slug, Guid id, Guid userId, string name, string description, string color, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var s = await st.GetStickyAsync(id, ct) ?? throw new VpException(VpError.RowMissing);
        if (s.OwnerId != userId) throw new VpException(VpError.Forbidden);
        if (name != "") s.Name = name;
        if (description != "") s.Description = description;
        if (color != "") s.Color = color;
        await st.UpdateStickyAsync(s, ct);
        return s;
    }

    public async Task DeleteStickyAsync(string slug, Guid id, Guid userId, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var s = await st.GetStickyAsync(id, ct) ?? throw new VpException(VpError.RowMissing);
        if (s.OwnerId != userId) throw new VpException(VpError.Forbidden);
        await st.DeleteStickyAsync(id, ct);
    }

    // ================= quick links =================
    public async Task<IReadOnlyList<WorkspaceUserLink>> ListLinksAsync(string slug, Guid userId, CancellationToken ct) =>
        await st.ListLinksAsync(await WorkspaceAccessAsync(slug, userId, ct), userId, ct);

    public async Task<WorkspaceUserLink> CreateLinkAsync(string slug, Guid userId, string title, string url, Guid? projectId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var l = new WorkspaceUserLink { Title = title, Url = url, OwnerId = userId, WorkspaceId = ws, ProjectId = projectId };
        await st.InsertLinkAsync(l, ct);
        return l;
    }

    public async Task<WorkspaceUserLink> UpdateLinkAsync(string slug, Guid id, Guid userId, string title, string url, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var l = await st.GetLinkAsync(id, ct) ?? throw new VpException(VpError.RowMissing);
        if (l.OwnerId != userId) throw new VpException(VpError.Forbidden);
        if (title != "") l.Title = title;
        if (url != "") l.Url = url;
        await st.UpdateLinkAsync(l, ct);
        return l;
    }

    public async Task DeleteLinkAsync(string slug, Guid id, Guid userId, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var l = await st.GetLinkAsync(id, ct) ?? throw new VpException(VpError.RowMissing);
        if (l.OwnerId != userId) throw new VpException(VpError.Forbidden);
        await st.DeleteLinkAsync(id, ct);
    }
}
