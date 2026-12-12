using System.Data;
using Dapper;
using Devlane.Application.ViewsPages;
using Devlane.Domain.Projects;
using Devlane.Domain.ViewsPages;

namespace Devlane.Infrastructure.Persistence.ViewsPages;

/// <summary>Port of IssueViewStore, PageStore (+ page_versions), StickyStore, WorkspaceUserLinkStore. Soft delete = set deleted_at.</summary>
public sealed class ViewsPagesStore(IDbConnectionFactory db) : IViewsPagesStore
{
    /// <summary>Chuyển Guid (có thể null) thành chuỗi.</summary>
    private static string S(Guid? g) => g?.ToString()!;
    /// <summary>Chuyển bool thành 1 hoặc 0.</summary>
    private static int B(bool b) => b ? 1 : 0;
    /// <summary>Bọc chuỗi thành tham số CLOB.</summary>
    private static ClobParam Clob(string? s) => new(s);

    // ---------------- issue views ----------------
    private const string ViewCols = @"id, name, description, query, filters, display_filters, display_properties, rich_filters, access_level, sort_order,
        logo_props, owned_by_id, is_locked, workspace_id, project_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task InsertViewAsync(IssueView v, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (v.Id == Guid.Empty)
        {
            v.Id = Guid.NewGuid();
        }
        v.CreatedAt = v.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issue_views (id, name, description, query, filters, display_filters, display_properties, rich_filters, access_level, sort_order,
                logo_props, owned_by_id, is_locked, workspace_id, project_id, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :name, :p_descr, :p_query, :filters, :dfilters, :dprops, :rich, :p_access, :p_sort, :logo, :p_owner, :p_locked, :ws, :pid, :now, :now, :cby, :uby)",
            new
            {
                id = v.Id.ToString(),
                name = v.Name,
                p_descr = Clob(v.Description),
                p_query = Clob(v.Query ?? "{}"),
                filters = Clob(v.Filters),
                dfilters = Clob(v.DisplayFilters),
                dprops = Clob(v.DisplayProperties),
                rich = Clob(v.RichFilters),
                p_access = v.AccessLevel,
                p_sort = v.SortOrder,
                logo = Clob(v.LogoProps),
                p_owner = v.OwnedById.ToString(),
                p_locked = B(v.IsLocked),
                ws = v.WorkspaceId.ToString(),
                pid = S(v.ProjectId),
                now = v.CreatedAt,
                cby = S(v.CreatedById),
                uby = S(v.UpdatedById),
            });
    }

    /// <inheritdoc />
    public async Task<IssueView?> GetViewAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IssueView>($"SELECT {ViewCols} FROM issue_views WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IssueView>> ListViewsAsync(Guid workspaceId, Guid? projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var proj = projectId is null ? "project_id IS NULL" : "project_id = :pid";
        return (await c.QueryAsync<IssueView>(
            $"SELECT {ViewCols} FROM issue_views WHERE workspace_id = :ws AND deleted_at IS NULL AND {proj} ORDER BY sort_order ASC, created_at ASC",
            new { ws = workspaceId.ToString(), pid = S(projectId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IssueView>> ListFavoritedViewsAsync(Guid workspaceId, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var cols = string.Join(", ", ViewCols.Split(',').Select(x => "issue_views." + x.Trim()));
        return (await c.QueryAsync<IssueView>(
            $@"SELECT {cols} FROM issue_views INNER JOIN user_favorites ON user_favorites.entity_identifier = issue_views.id AND user_favorites.entity_type = :et
               WHERE issue_views.workspace_id = :ws AND user_favorites.user_id = :usr AND issue_views.deleted_at IS NULL ORDER BY issue_views.name ASC",
            new { et = FavoriteTypes.TypeIssueView, ws = workspaceId.ToString(), usr = userId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateViewAsync(IssueView v, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        v.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE issue_views SET name = :name, description = :p_descr, query = :p_query, filters = :filters, display_filters = :dfilters,
                display_properties = :dprops, updated_at = :now WHERE id = :id",
            new
            {
                id = v.Id.ToString(),
                name = v.Name,
                p_descr = Clob(v.Description),
                p_query = Clob(v.Query ?? "{}"),
                filters = Clob(v.Filters),
                dfilters = Clob(v.DisplayFilters),
                dprops = Clob(v.DisplayProperties),
                now = v.UpdatedAt,
            });
    }

    /// <inheritdoc />
    public async Task DeleteViewAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issue_views SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    // ---------------- pages ----------------
    private const string PageCols = @"id, name, description_html, owned_by_id, workspace_id, access_level, color, parent_id, archived_at, is_locked, view_props,
        logo_props, is_global, moved_to_page, moved_to_project, sort_order, created_at, updated_at, created_by_id, updated_by_id";

    /// <summary>Thêm một trang trong transaction cho trước.</summary>
    private static async Task InsertPageAsync(IDbConnection c, IDbTransaction? tx, Page p)
    {
        if (p.Id == Guid.Empty)
        {
            p.Id = Guid.NewGuid();
        }
        p.CreatedAt = p.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO pages (id, name, description_html, owned_by_id, workspace_id, access_level, color, parent_id, is_locked, is_global, sort_order,
                created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :name, :html, :p_owner, :ws, :p_access, :p_color, :p_parent, 0, 0, :p_sort, :now, :now, :cby, :uby)",
            new
            {
                id = p.Id.ToString(),
                name = p.Name,
                html = Clob(p.DescriptionHtml),
                p_owner = p.OwnedById.ToString(),
                ws = p.WorkspaceId.ToString(),
                p_access = p.AccessLevel,
                p_color = p.Color,
                p_parent = S(p.ParentId),
                p_sort = p.SortOrder,
                now = p.CreatedAt,
                cby = S(p.CreatedById),
                uby = S(p.UpdatedById),
            }, tx);
    }

    /// <summary>Thêm liên kết giữa trang và project.</summary>
    private static Task InsertProjectLinkAsync(IDbConnection c, IDbTransaction tx, Guid projectId, Guid pageId, Guid workspaceId, Guid? by) =>
        c.ExecuteAsync(
            @"INSERT INTO project_pages (id, project_id, page_id, workspace_id, created_at, updated_at, created_by_id)
              VALUES (:id, :pid, :p_page, :ws, :now, :now, :p_by)",
            new { id = Guid.NewGuid().ToString(), pid = projectId.ToString(), p_page = pageId.ToString(), ws = workspaceId.ToString(), now = DateTime.UtcNow, p_by = S(by) }, tx);

    /// <summary>Inserts the page and its project link(s) atomically (CreateWithProjectLink / DuplicateInTransaction).</summary>
    public async Task CreatePageAsync(Page p, IEnumerable<Guid> projectIds, Guid? createdBy, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        await InsertPageAsync(c, tx, p);
        foreach (var pid in projectIds)
        {
            await InsertProjectLinkAsync(c, tx, pid, p.Id, p.WorkspaceId, createdBy);
        }
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task<Page?> GetPageAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Page>($"SELECT {PageCols} FROM pages WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <summary>Dựng điều kiện lọc cho danh sách trang.</summary>
    private static (string Where, DynamicParameters P) Filters(ListPagesOpts o, DynamicParameters p)
    {
        var w = o.Archived == true ? " AND pages.archived_at IS NOT NULL" : " AND pages.archived_at IS NULL";
        if (o.OnlyRoots)
        {
            w += " AND pages.parent_id IS NULL";
        }
        else if (o.ParentId is { } par && par != Guid.Empty)
        {
            w += " AND pages.parent_id = :f_parent";
            p.Add("f_parent", par.ToString());
        }
        if (o.OwnerId is { } ow)
        {
            w += " AND pages.owned_by_id = :f_owner";
            p.Add("f_owner", ow.ToString());
        }
        var s = o.Search.Trim();
        if (s != "")
        {
            w += " AND LOWER(pages.name) LIKE :f_search";
            p.Add("f_search", "%" + s.ToLowerInvariant() + "%");
        }
        return (w, p);
    }

    private static string PageColsQ => string.Join(", ", PageCols.Split(',').Select(x => "pages." + x.Trim()));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Page>> ListPagesByWorkspaceAsync(Guid workspaceId, ListPagesOpts o, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        p.Add("ws", workspaceId.ToString());
        var (w, _) = Filters(o, p);
        return (await c.QueryAsync<Page>(
            $"SELECT {PageColsQ} FROM pages WHERE pages.workspace_id = :ws AND pages.deleted_at IS NULL{w} ORDER BY pages.sort_order ASC, pages.created_at ASC", p)).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Page>> ListPagesByProjectAsync(Guid projectId, ListPagesOpts o, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        p.Add("pid", projectId.ToString());
        var (w, _) = Filters(o, p);
        return (await c.QueryAsync<Page>(
            $@"SELECT {PageColsQ} FROM pages INNER JOIN project_pages ON project_pages.page_id = pages.id AND project_pages.deleted_at IS NULL
               WHERE project_pages.project_id = :pid AND pages.deleted_at IS NULL{w} ORDER BY pages.sort_order ASC, pages.created_at ASC", p)).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Page>> ListChildrenAsync(Guid parentId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Page>(
            $"SELECT {PageCols} FROM pages WHERE parent_id = :id AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC", new { id = parentId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListProjectIdsForPageAsync(Guid pageId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT project_id FROM project_pages WHERE page_id = :id AND deleted_at IS NULL", new { id = pageId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdatePageMetaAsync(Page p, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        p.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE pages SET name = :name, access_level = :p_access, parent_id = :p_parent, logo_props = :logo, updated_by_id = :uby, updated_at = :now WHERE id = :id",
            new { id = p.Id.ToString(), name = p.Name, p_access = p.AccessLevel, p_parent = S(p.ParentId), logo = Clob(p.LogoProps), uby = S(p.UpdatedById), now = p.UpdatedAt });
    }

    /// <inheritdoc />
    public async Task UpdatePageContentAsync(Guid id, string html, Guid updatedBy, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE pages SET description_html = :html, updated_by_id = :uby, updated_at = :now WHERE id = :id",
            new { id = id.ToString(), html = Clob(html), uby = updatedBy.ToString(), now = DateTime.UtcNow });
    }

    /// <inheritdoc />
    public async Task SetLockedAsync(Guid id, bool locked, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE pages SET is_locked = :l, updated_at = :now WHERE id = :id", new { l = B(locked), now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task UnarchivePageAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE pages SET archived_at = NULL, updated_at = :now WHERE id = :id", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <summary>Archives the page and every descendant (not-yet-archived) in one transaction.</summary>
    public async Task ArchiveTreeAsync(Guid rootId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE pages SET archived_at = :now, updated_at = :now WHERE id = :id", new { now, id = rootId.ToString() }, tx);
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);
        var seen = new HashSet<Guid> { rootId };
        while (queue.Count > 0)
        {
            var next = queue.Dequeue();
            var kids = (await c.QueryAsync<Guid>("SELECT id FROM pages WHERE parent_id = :id AND deleted_at IS NULL", new { id = next.ToString() }, tx)).AsList();
            foreach (var k in kids)
            {
                if (!seen.Add(k))
                {
                    continue;
                }
                await c.ExecuteAsync("UPDATE pages SET archived_at = :now, updated_at = :now WHERE id = :id AND archived_at IS NULL", new { now, id = k.ToString() }, tx);
                queue.Enqueue(k);
            }
        }
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task DeletePageAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE pages SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <summary>Thu thập id của một trang và toàn bộ trang con cháu.</summary>
    private static async Task<List<Guid>> CollectSubtreeAsync(IDbConnection c, IDbTransaction? tx, Guid rootId, Guid workspaceId)
    {
        var ids = new List<Guid> { rootId };
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var parent = queue.Dequeue();
            var kids = await c.QueryAsync<Guid>("SELECT id FROM pages WHERE parent_id = :p AND workspace_id = :ws AND deleted_at IS NULL",
                new { p = parent.ToString(), ws = workspaceId.ToString() }, tx);
            foreach (var k in kids)
            {
                if (ids.Contains(k))
                {
                    continue;
                }
                ids.Add(k);
                queue.Enqueue(k);
            }
        }
        return ids;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Page>> SubtreePagesAsync(Guid rootId, Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var ids = await CollectSubtreeAsync(c, null, rootId, workspaceId);
        var list = new List<Page>();
        foreach (var id in ids)
        {
            var p = await c.QueryFirstOrDefaultAsync<Page>($"SELECT {PageCols} FROM pages WHERE id = :id AND workspace_id = :ws AND deleted_at IS NULL",
                new { id = id.ToString(), ws = workspaceId.ToString() });
            if (p is not null)
            {
                list.Add(p);
            }
        }
        return list;
    }

    /// <summary>Returns false when the subtree no longer matches the vetted ids (ErrSubtreeChanged).</summary>
    public async Task<bool> MoveTreeToProjectAsync(Guid rootId, IReadOnlyList<Guid> ids, Guid targetProjectId, Guid workspaceId, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var current = await CollectSubtreeAsync(c, tx, rootId, workspaceId);
        if (current.Count != ids.Count || !current.ToHashSet().SetEquals(ids))
        {
            tx.Rollback();
            return false;
        }
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE pages SET parent_id = NULL, updated_by_id = :u, updated_at = :now WHERE id = :id AND workspace_id = :ws",
            new { u = userId.ToString(), now, id = rootId.ToString(), ws = workspaceId.ToString() }, tx);
        foreach (var id in ids)
        {
            await c.ExecuteAsync("DELETE FROM project_pages WHERE page_id = :id AND workspace_id = :ws", new { id = id.ToString(), ws = workspaceId.ToString() }, tx);
            await InsertProjectLinkAsync(c, tx, targetProjectId, id, workspaceId, userId);
            await c.ExecuteAsync("UPDATE pages SET updated_by_id = :u WHERE id = :id AND workspace_id = :ws", new { u = userId.ToString(), id = id.ToString(), ws = workspaceId.ToString() }, tx);
        }
        tx.Commit();
        return true;
    }

    // ---------------- page versions ----------------
    private const string VerCols = "id, page_id, workspace_id, last_saved_at, owned_by_id, description_html, description_stripped, description_json, sub_pages_data, created_at, updated_at";

    /// <inheritdoc />
    public async Task CreateVersionAsync(PageVersion v, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var now = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO page_versions (id, page_id, workspace_id, last_saved_at, owned_by_id, description_html, description_stripped, created_at, updated_at)
              VALUES (:id, :p_page, :ws, :now, :p_owner, :html, :stripped, :now, :now)",
            new
            {
                id = Guid.NewGuid().ToString(),
                p_page = v.PageId.ToString(),
                ws = v.WorkspaceId.ToString(),
                now,
                p_owner = v.OwnedById.ToString(),
                html = Clob(v.DescriptionHtml),
                stripped = Clob(v.DescriptionStripped)
            });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PageVersion>> ListVersionsAsync(Guid pageId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<PageVersion>($"SELECT {VerCols} FROM page_versions WHERE page_id = :id ORDER BY last_saved_at DESC", new { id = pageId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<PageVersion?> GetVersionAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<PageVersion>($"SELECT {VerCols} FROM page_versions WHERE id = :id", new { id = id.ToString() });
    }

    // ---------------- stickies ----------------
    private const string StickyCols = "id, name, color, description, sort_order, workspace_id, owner_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task InsertStickyAsync(Sticky s, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (s.Id == Guid.Empty)
        {
            s.Id = Guid.NewGuid();
        }
        s.CreatedAt = s.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO stickies (id, name, color, description, sort_order, workspace_id, owner_id, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :name, :p_color, :p_descr, :p_sort, :ws, :p_owner, :now, :now, :cby, :uby)",
            new
            {
                id = s.Id.ToString(),
                name = s.Name,
                p_color = s.Color,
                p_descr = Clob(s.Description),
                p_sort = s.SortOrder,
                ws = s.WorkspaceId.ToString(),
                p_owner = s.OwnerId.ToString(),
                now = s.CreatedAt,
                cby = S(s.CreatedById),
                uby = S(s.UpdatedById)
            });
    }

    /// <inheritdoc />
    public async Task<Sticky?> GetStickyAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Sticky>($"SELECT {StickyCols} FROM stickies WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Sticky>> ListStickiesAsync(Guid workspaceId, Guid ownerId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Sticky>(
            $"SELECT {StickyCols} FROM stickies WHERE workspace_id = :ws AND owner_id = :o AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { ws = workspaceId.ToString(), o = ownerId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateStickyAsync(Sticky s, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        s.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE stickies SET name = :name, color = :p_color, description = :p_descr, updated_at = :now WHERE id = :id",
            new { id = s.Id.ToString(), name = s.Name, p_color = s.Color, p_descr = Clob(s.Description), now = s.UpdatedAt });
    }

    /// <inheritdoc />
    public async Task DeleteStickyAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE stickies SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    // ---------------- quick links ----------------
    private const string LinkCols = "id, title, url, metadata, owner_id, workspace_id, project_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task InsertLinkAsync(WorkspaceUserLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (l.Id == Guid.Empty)
        {
            l.Id = Guid.NewGuid();
        }
        l.CreatedAt = l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO workspace_user_links (id, title, url, metadata, owner_id, workspace_id, project_id, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :title, :url, :meta, :p_owner, :ws, :pid, :now, :now, :cby, :uby)",
            new
            {
                id = l.Id.ToString(),
                title = l.Title,
                url = Clob(l.Url),
                meta = Clob(l.Metadata),
                p_owner = l.OwnerId.ToString(),
                ws = l.WorkspaceId.ToString(),
                pid = S(l.ProjectId),
                now = l.CreatedAt,
                cby = S(l.CreatedById),
                uby = S(l.UpdatedById)
            });
    }

    /// <inheritdoc />
    public async Task<WorkspaceUserLink?> GetLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceUserLink>($"SELECT {LinkCols} FROM workspace_user_links WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkspaceUserLink>> ListLinksAsync(Guid workspaceId, Guid ownerId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WorkspaceUserLink>(
            $"SELECT {LinkCols} FROM workspace_user_links WHERE workspace_id = :ws AND owner_id = :o AND deleted_at IS NULL ORDER BY created_at DESC",
            new { ws = workspaceId.ToString(), o = ownerId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateLinkAsync(WorkspaceUserLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE workspace_user_links SET title = :title, url = :url, updated_at = :now WHERE id = :id",
            new { id = l.Id.ToString(), title = l.Title, url = Clob(l.Url), now = l.UpdatedAt });
    }

    /// <inheritdoc />
    public async Task DeleteLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspace_user_links SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}
