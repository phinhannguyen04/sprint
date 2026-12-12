using System.Text;
using System.Text.Json.Nodes;
using Devlane.Application.Common;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Projects;
using Devlane.Domain.ViewsPages;

namespace Devlane.Application.ViewsPages;

/// <summary>Nghiệp vụ view, page, sticky và liên kết nhanh.</summary>
public sealed class ViewsPagesService(IViewsPagesStore st, WorkspaceService wss, ProjectService projects, IFavoriteStore favs)
{
    // ---------- guards ----------
    /// <summary>Lấy id workspace nếu người dùng có quyền; ném lỗi cấm nếu không.</summary>
    private async Task<Guid> WorkspaceAccessAsync(string slug, Guid userId, CancellationToken ct)
    {
        try
        {
            return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id;
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<VpError>(VpError.Forbidden);
        }
    }

    /// <summary>Kiểm tra quyền truy cập project, chuyển lỗi sang lỗi view/page.</summary>
    private async Task ProjectAccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        try
        {
            await projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true);
        }
        catch (ServiceException<ProjectError> e)
        {
            throw new ServiceException<VpError>(e.Code == ProjectError.Forbidden ? VpError.Forbidden : VpError.ProjectNotFound);
        }
    }

    // ================= issue views =================
    /// <summary>Liệt kê view của workspace hoặc project.</summary>
    public async Task<IReadOnlyList<IssueView>> ListViewsAsync(string slug, Guid? projectId, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        if (projectId is { } pid)
        {
            await ProjectAccessAsync(slug, pid, userId, ct);
        }
        var list = await st.ListViewsAsync(ws, projectId, ct);
        if (list.Count > 0)
        {
            var fav = (await favs.ListEntityIdsByUserAsync(userId, FavoriteTypes.TypeIssueView, ws, ct)).ToHashSet();
            foreach (var v in list)
            {
                if (fav.Contains(v.Id))
                {
                    v.IsFavorite = true;
                }
            }
        }
        return list;
    }

    /// <summary>Liệt kê các view được yêu thích.</summary>
    public async Task<IReadOnlyList<IssueView>> ListFavoriteViewsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var list = await st.ListFavoritedViewsAsync(ws, userId, ct);
        foreach (var v in list)
        {
            v.IsFavorite = true;
        }
        return list;
    }

    /// <summary>Tạo một view mới.</summary>
    public async Task<IssueView> CreateViewAsync(string slug, Guid? projectId, Guid userId, string name, string description,
        JsonObject? query, JsonObject? filters, JsonObject? displayFilters, JsonObject? displayProperties, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        if (projectId is { } pid)
        {
            await ProjectAccessAsync(slug, pid, userId, ct);
        }
        var v = new IssueView
        {
            Name = name,
            Description = description,
            Query = (query ?? new JsonObject()).ToJsonString(),
            Filters = (filters ?? new JsonObject()).ToJsonString(),
            DisplayFilters = (displayFilters ?? new JsonObject()).ToJsonString(),
            DisplayProperties = (displayProperties ?? new JsonObject()).ToJsonString(),
            RichFilters = "{}",
            AccessLevel = 1,
            OwnedById = userId,
            WorkspaceId = ws,
            ProjectId = projectId,
        };
        await st.InsertViewAsync(v, ct);
        return v;
    }

    /// <summary>Lấy view thuộc workspace; ném lỗi nếu không tìm thấy.</summary>
    private async Task<IssueView> ViewInWorkspaceAsync(Guid ws, Guid viewId, CancellationToken ct)
    {
        var v = await st.GetViewAsync(viewId, ct) ?? throw new ServiceException<VpError>(VpError.ViewNotFound);
        if (v.WorkspaceId != ws)
        {
            throw new ServiceException<VpError>(VpError.ViewNotFound);
        }
        return v;
    }

    /// <summary>Lấy một view kèm trạng thái yêu thích.</summary>
    public async Task<IssueView> GetViewAsync(string slug, Guid viewId, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var v = await ViewInWorkspaceAsync(ws, viewId, ct);
        v.IsFavorite = await favs.IsFavoritedAsync(userId, FavoriteTypes.TypeIssueView, viewId, ct);
        return v;
    }

    /// <summary>Cập nhật view; chỉ chủ sở hữu được sửa.</summary>
    public async Task<IssueView> UpdateViewAsync(string slug, Guid viewId, Guid userId, string name, string description,
        JsonObject? query, JsonObject? filters, JsonObject? displayFilters, JsonObject? displayProperties, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var v = await st.GetViewAsync(viewId, ct) ?? throw new ServiceException<VpError>(VpError.ViewNotFound);
        if (v.OwnedById != userId)
        {
            throw new ServiceException<VpError>(VpError.ViewNotFound);
        }
        if (name != "")
        {
            v.Name = name;
        }
        if (description != "")
        {
            v.Description = description;
        }
        if (query is not null)
        {
            v.Query = query.ToJsonString();
        }
        if (filters is not null)
        {
            v.Filters = filters.ToJsonString();
        }
        if (displayFilters is not null)
        {
            v.DisplayFilters = displayFilters.ToJsonString();
        }
        if (displayProperties is not null)
        {
            v.DisplayProperties = displayProperties.ToJsonString();
        }
        await st.UpdateViewAsync(v, ct);
        return v;
    }

    /// <summary>Xoá view; chỉ chủ sở hữu được xoá.</summary>
    public async Task DeleteViewAsync(string slug, Guid viewId, Guid userId, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var v = await st.GetViewAsync(viewId, ct) ?? throw new ServiceException<VpError>(VpError.ViewNotFound);
        if (v.OwnedById != userId)
        {
            throw new ServiceException<VpError>(VpError.ViewNotFound);
        }
        await st.DeleteViewAsync(viewId, ct);
    }

    /// <summary>Thêm hoặc gỡ view khỏi mục yêu thích.</summary>
    public async Task SetViewFavoriteAsync(string slug, Guid viewId, Guid userId, bool add, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var v = await ViewInWorkspaceAsync(ws, viewId, ct);
        if (v.ProjectId is { } pid)
        {
            await ProjectAccessAsync(slug, pid, userId, ct);
        }
        if (add)
        {
            await favs.AddEntityAsync(new UserFavorite
            {
                Name = "issue_view",
                Type = "issue_view",
                EntityType = FavoriteTypes.TypeIssueView,
                EntityIdentifier = viewId,
                WorkspaceId = ws,
                ProjectId = v.ProjectId,
                UserId = userId,
            }, ct);
        }
        else
        {
            await favs.RemoveEntityAsync(userId, FavoriteTypes.TypeIssueView, viewId, ct);
        }
    }

    // ================= pages =================
    /// <summary>Kiểm tra người dùng có được xem trang hay không.</summary>
    private static bool CanView(Page p, Guid userId, bool isMember) => isMember && (p.OwnedById == userId || p.AccessLevel == PageAccess.Public);

    /// <summary>Kiểm tra người dùng có được sửa nội dung trang hay không.</summary>
    private static bool CanEditContent(Page p, Guid userId, bool isMember)
    {
        if (!isMember || p.ArchivedAt is not null)
        {
            return false;
        }
        if (p.OwnedById == userId)
        {
            return true;
        }
        if (p.IsLocked)
        {
            return false;
        }
        return p.AccessLevel == PageAccess.Public;
    }

    /// <summary>Kiểm tra người dùng có được sửa thông tin trang (chỉ chủ sở hữu).</summary>
    private static bool CanEditMeta(Page p, Guid userId, bool isMember) => isMember && p.OwnedById == userId;

    /// <summary>Nạp trang và kiểm tra quyền xem.</summary>
    private async Task<Page> LoadAndCheckViewAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        Guid wsId;
        try
        {
            wsId = (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id;
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<VpError>(VpError.PageNotFound);
        } // missing workspace / non-member: both 404 "Not found"
        var p = await st.GetPageAsync(pageId, ct) ?? throw new ServiceException<VpError>(VpError.PageNotFound);
        if (p.WorkspaceId != wsId || !CanView(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageNotFound);
        }
        return p;
    }

    /// <summary>Lọc bỏ các trang riêng tư của người khác.</summary>
    private static IReadOnlyList<Page> Visible(IReadOnlyList<Page> pages, Guid userId) =>
        pages.Where(p => !(p.AccessLevel == PageAccess.Private && p.OwnedById != userId)).ToList();

    /// <summary>Liệt kê trang của workspace hoặc project theo bộ lọc.</summary>
    public async Task<IReadOnlyList<Page>> ListPagesAsync(string slug, Guid? projectId, Guid userId, ListPagesOpts opts, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        IReadOnlyList<Page> pages;
        if (projectId is { } pid)
        {
            await ProjectAccessAsync(slug, pid, userId, ct);
            pages = await st.ListPagesByProjectAsync(pid, opts, ct);
        }
        else
        {
            pages = await st.ListPagesByWorkspaceAsync(ws, opts, ct);
        }
        return Visible(pages, userId);
    }

    /// <summary>Liệt kê các trang con mà người dùng được xem.</summary>
    public async Task<IReadOnlyList<Page>> ListChildrenAsync(string slug, Guid parentId, Guid userId, CancellationToken ct)
    {
        var parent = await LoadAndCheckViewAsync(slug, parentId, userId, ct);
        return Visible(await st.ListChildrenAsync(parent.Id, ct), userId);
    }

    /// <summary>Lấy một trang mà người dùng được xem.</summary>
    public Task<Page> GetPageAsync(string slug, Guid pageId, Guid userId, CancellationToken ct) => LoadAndCheckViewAsync(slug, pageId, userId, ct);

    /// <summary>Tạo trang mới trong workspace hoặc project.</summary>
    public async Task<Page> CreatePageAsync(string slug, Guid? projectId, Guid userId, string name, string html, short access, Guid? parentId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        if (projectId is { } pid)
        {
            await ProjectAccessAsync(slug, pid, userId, ct);
        }
        if (access != PageAccess.Public && access != PageAccess.Private)
        {
            access = PageAccess.Public;
        }
        if (html == "")
        {
            html = "<p></p>";
        }
        if (name == "")
        {
            name = "Untitled page";
        }
        if (parentId is { } par)
        {
            try
            {
                await LoadAndCheckViewAsync(slug, par, userId, ct);
            }
            catch (ServiceException<VpError>)
            {
                throw new ServiceException<VpError>(VpError.PageBadParent);
            }
        }
        var p = new Page
        {
            Name = name,
            DescriptionHtml = html,
            OwnedById = userId,
            WorkspaceId = ws,
            AccessLevel = access,
            ParentId = parentId,
            CreatedById = userId,
            UpdatedById = userId,
        };
        await st.CreatePageAsync(p, projectId is { } x ? [x] : [], userId, ct);
        await TryVersionAsync(p.Id, ws, userId, html, ct);
        return p;
    }

    /// <summary>Lưu phiên bản trang, lỗi chỉ được ghi log.</summary>
    private async Task TryVersionAsync(Guid pageId, Guid ws, Guid userId, string html, CancellationToken ct)
    {
        try
        {
            await st.CreateVersionAsync(new PageVersion { PageId = pageId, WorkspaceId = ws, OwnedById = userId, DescriptionHtml = html, DescriptionStripped = StripHtml(html) }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException) { /* best-effort, as in Go */ }
    }

    /// <summary>Cập nhật thông tin của trang.</summary>
    public async Task<Page> UpdateMetaAsync(string slug, Guid pageId, Guid userId, PageMetaUpdate m, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        if (p.ArchivedAt is not null)
        {
            throw new ServiceException<VpError>(VpError.PageArchived);
        }
        if (m.Name is not null)
        {
            p.Name = m.Name.Trim();
        }
        if (m.Access is { } a)
        {
            if (a != PageAccess.Public && a != PageAccess.Private)
            {
                throw new ServiceException<VpError>(VpError.PageBadRequest);
            }
            p.AccessLevel = a;
        }
        if (m.ClearParent)
        {
            p.ParentId = null;
        }
        else if (m.ParentId is { } par)
        {
            await ValidateParentAsync(slug, p, par, userId, ct);
            p.ParentId = par;
        }
        if (m.SetLogoProps)
        {
            p.LogoProps = m.LogoProps;
        }
        p.UpdatedById = userId;
        await st.UpdatePageMetaAsync(p, ct);
        return p;
    }

    /// <summary>Kiểm tra trang cha hợp lệ, không tạo vòng lặp.</summary>
    private async Task ValidateParentAsync(string slug, Page page, Guid parentId, Guid userId, CancellationToken ct)
    {
        if (parentId == page.Id)
        {
            throw new ServiceException<VpError>(VpError.PageBadParent);
        }
        Page cursor;
        try
        {
            cursor = await LoadAndCheckViewAsync(slug, parentId, userId, ct);
        }
        catch (ServiceException<VpError>)
        {
            throw new ServiceException<VpError>(VpError.PageBadParent);
        }
        for (var i = 0; i < 64 && cursor.ParentId is not null; i++)
        {
            if (cursor.ParentId == page.Id)
            {
                throw new ServiceException<VpError>(VpError.PageBadParent);
            }
            var next = await st.GetPageAsync(cursor.ParentId.Value, ct);
            if (next is null)
            {
                break;
            }
            cursor = next;
        }
    }

    /// <summary>Chuyển trang sang project khác.</summary>
    public async Task<Page> MoveAsync(string slug, Guid pageId, Guid userId, Guid targetProjectId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        if (p.ArchivedAt is not null)
        {
            throw new ServiceException<VpError>(VpError.PageArchived);
        }
        await ProjectAccessAsync(slug, targetProjectId, userId, ct);
        var projectIds = await st.ListProjectIdsForPageAsync(pageId, ct);
        if (projectIds.Count == 1 && projectIds[0] == targetProjectId)
        {
            throw new ServiceException<VpError>(VpError.PageSameProject);
        }
        var subtree = await st.SubtreePagesAsync(pageId, p.WorkspaceId, ct);
        var ids = new List<Guid>();
        foreach (var s in subtree)
        {
            if (!CanEditMeta(s, userId, true))
            {
                throw new ServiceException<VpError>(VpError.PageReadOnly);
            }
            ids.Add(s.Id);
        }
        if (!await st.MoveTreeToProjectAsync(pageId, ids, targetProjectId, p.WorkspaceId, userId, ct))
        {
            throw new ServiceException<VpError>(VpError.PageMoveConflict);
        }
        return await st.GetPageAsync(pageId, ct) ?? throw new ServiceException<VpError>(VpError.RowMissing);
    }

    /// <summary>Cập nhật nội dung trang và lưu phiên bản.</summary>
    public async Task<Page> UpdateContentAsync(string slug, Guid pageId, Guid userId, string html, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditContent(p, userId, true))
        {
            if (p.ArchivedAt is not null)
            {
                throw new ServiceException<VpError>(VpError.PageArchived);
            }
            if (p.IsLocked)
            {
                throw new ServiceException<VpError>(VpError.PageLocked);
            }
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        await st.UpdatePageContentAsync(p.Id, html, userId, ct);
        p.DescriptionHtml = html;
        p.UpdatedById = userId;
        await TryVersionAsync(p.Id, p.WorkspaceId, userId, html, ct);
        return p;
    }

    /// <summary>Khoá hoặc mở khoá trang.</summary>
    public async Task SetLockAsync(string slug, Guid pageId, Guid userId, bool lockIt, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        await st.SetLockedAsync(p.Id, lockIt, ct);
    }

    /// <summary>Lưu trữ hoặc bỏ lưu trữ trang cùng cây con.</summary>
    public async Task SetArchiveAsync(string slug, Guid pageId, Guid userId, bool archive, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        if (archive)
        {
            await st.ArchiveTreeAsync(p.Id, ct);
        }
        else
        {
            await st.UnarchivePageAsync(p.Id, ct);
        }
    }

    /// <summary>Xoá trang đã được lưu trữ.</summary>
    public async Task DeletePageAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditMeta(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        if (p.ArchivedAt is null)
        {
            throw new ServiceException<VpError>(VpError.PageNotArchived);
        }
        await st.DeletePageAsync(p.Id, ct);
    }

    /// <summary>Nhân bản một trang.</summary>
    public async Task<Page> DuplicateAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        var src = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        var dup = new Page
        {
            Name = (src.Name ?? "").Trim() + " (Copy)",
            DescriptionHtml = src.DescriptionHtml,
            OwnedById = userId,
            WorkspaceId = src.WorkspaceId,
            AccessLevel = src.AccessLevel,
            Color = src.Color,
            ParentId = src.ParentId,
            CreatedById = userId,
            UpdatedById = userId,
        };
        var projectIds = await st.ListProjectIdsForPageAsync(src.Id, ct);
        await st.CreatePageAsync(dup, projectIds, userId, ct);
        await TryVersionAsync(dup.Id, dup.WorkspaceId, userId, dup.DescriptionHtml ?? "", ct);
        return dup;
    }

    /// <summary>Liệt kê lịch sử phiên bản của trang.</summary>
    public async Task<IReadOnlyList<PageVersion>> ListVersionsAsync(string slug, Guid pageId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        return await st.ListVersionsAsync(p.Id, ct);
    }

    /// <summary>Lấy một phiên bản thuộc trang.</summary>
    public async Task<PageVersion> GetVersionAsync(string slug, Guid pageId, Guid versionId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        var v = await st.GetVersionAsync(versionId, ct);
        if (v is null || v.PageId != p.Id)
        {
            throw new ServiceException<VpError>(VpError.PageNotFound);
        }
        return v;
    }

    /// <summary>Khôi phục nội dung trang về một phiên bản cũ.</summary>
    public async Task<Page> RestoreVersionAsync(string slug, Guid pageId, Guid versionId, Guid userId, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (!CanEditContent(p, userId, true))
        {
            throw new ServiceException<VpError>(VpError.PageReadOnly);
        }
        var v = await st.GetVersionAsync(versionId, ct);
        if (v is null || v.PageId != p.Id)
        {
            throw new ServiceException<VpError>(VpError.PageNotFound);
        }
        var html = v.DescriptionHtml ?? "";
        await st.UpdatePageContentAsync(p.Id, html, userId, ct);
        p.DescriptionHtml = html;
        p.UpdatedById = userId;
        await TryVersionAsync(p.Id, p.WorkspaceId, userId, html, ct);
        return p;
    }

    /// <summary>Thêm hoặc gỡ trang khỏi mục yêu thích.</summary>
    public async Task SetPageFavoriteAsync(string slug, Guid pageId, Guid userId, bool add, CancellationToken ct)
    {
        var p = await LoadAndCheckViewAsync(slug, pageId, userId, ct);
        if (add)
        {
            await favs.AddEntityAsync(new UserFavorite
            {
                Name = "page",
                Type = "page",
                EntityType = FavoriteTypes.TypePage,
                EntityIdentifier = p.Id,
                WorkspaceId = p.WorkspaceId,
                UserId = userId,
            }, ct);
        }
        else
        {
            await favs.RemoveEntityAsync(userId, FavoriteTypes.TypePage, p.Id, ct);
        }
    }

    /// <summary>Liệt kê id các trang được yêu thích.</summary>
    public async Task<IReadOnlyList<Guid>> ListFavoritePageIdsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        return await favs.ListEntityIdsByUserAsync(userId, FavoriteTypes.TypePage, ws, ct);
    }

    /// <summary>Plain-text approximation of an HTML body: drop tags, collapse whitespace.</summary>
    public static string StripHtml(string html)
    {
        if (html == "")
        {
            return "";
        }
        var b = new StringBuilder();
        var inTag = false;
        foreach (var r in html)
        {
            if (r == '<')
            {
                inTag = true;
            }
            else if (r == '>')
            {
                inTag = false;
            }
            else if (!inTag)
            {
                b.Append(r);
            }
        }
        return string.Join(" ", b.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    // ================= stickies =================
    /// <summary>Liệt kê sticky của người dùng.</summary>
    public async Task<IReadOnlyList<Sticky>> ListStickiesAsync(string slug, Guid userId, CancellationToken ct) =>
        await st.ListStickiesAsync(await WorkspaceAccessAsync(slug, userId, ct), userId, ct);

    /// <summary>Tạo sticky mới.</summary>
    public async Task<Sticky> CreateStickyAsync(string slug, Guid userId, string name, string description, string color, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var s = new Sticky { Name = name == "" ? "Untitled" : name, Description = description, Color = color == "" ? "#0d0d0d" : color, WorkspaceId = ws, OwnerId = userId };
        await st.InsertStickyAsync(s, ct);
        return s;
    }

    /// <summary>Cập nhật sticky của chính người dùng.</summary>
    public async Task<Sticky> UpdateStickyAsync(string slug, Guid id, Guid userId, string name, string description, string color, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var s = await st.GetStickyAsync(id, ct) ?? throw new ServiceException<VpError>(VpError.RowMissing);
        if (s.OwnerId != userId)
        {
            throw new ServiceException<VpError>(VpError.Forbidden);
        }
        if (name != "")
        {
            s.Name = name;
        }
        if (description != "")
        {
            s.Description = description;
        }
        if (color != "")
        {
            s.Color = color;
        }
        await st.UpdateStickyAsync(s, ct);
        return s;
    }

    /// <summary>Xoá sticky của chính người dùng.</summary>
    public async Task DeleteStickyAsync(string slug, Guid id, Guid userId, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var s = await st.GetStickyAsync(id, ct) ?? throw new ServiceException<VpError>(VpError.RowMissing);
        if (s.OwnerId != userId)
        {
            throw new ServiceException<VpError>(VpError.Forbidden);
        }
        await st.DeleteStickyAsync(id, ct);
    }

    // ================= quick links =================
    /// <summary>Liệt kê liên kết nhanh của người dùng.</summary>
    public async Task<IReadOnlyList<WorkspaceUserLink>> ListLinksAsync(string slug, Guid userId, CancellationToken ct) =>
        await st.ListLinksAsync(await WorkspaceAccessAsync(slug, userId, ct), userId, ct);

    /// <summary>Tạo liên kết nhanh.</summary>
    public async Task<WorkspaceUserLink> CreateLinkAsync(string slug, Guid userId, string title, string url, Guid? projectId, CancellationToken ct)
    {
        var ws = await WorkspaceAccessAsync(slug, userId, ct);
        var l = new WorkspaceUserLink { Title = title, Url = url, OwnerId = userId, WorkspaceId = ws, ProjectId = projectId };
        await st.InsertLinkAsync(l, ct);
        return l;
    }

    /// <summary>Cập nhật liên kết nhanh của chính người dùng.</summary>
    public async Task<WorkspaceUserLink> UpdateLinkAsync(string slug, Guid id, Guid userId, string title, string url, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var l = await st.GetLinkAsync(id, ct) ?? throw new ServiceException<VpError>(VpError.RowMissing);
        if (l.OwnerId != userId)
        {
            throw new ServiceException<VpError>(VpError.Forbidden);
        }
        if (title != "")
        {
            l.Title = title;
        }
        if (url != "")
        {
            l.Url = url;
        }
        await st.UpdateLinkAsync(l, ct);
        return l;
    }

    /// <summary>Xoá liên kết nhanh của chính người dùng.</summary>
    public async Task DeleteLinkAsync(string slug, Guid id, Guid userId, CancellationToken ct)
    {
        await WorkspaceAccessAsync(slug, userId, ct);
        var l = await st.GetLinkAsync(id, ct) ?? throw new ServiceException<VpError>(VpError.RowMissing);
        if (l.OwnerId != userId)
        {
            throw new ServiceException<VpError>(VpError.Forbidden);
        }
        await st.DeleteLinkAsync(id, ct);
    }
}
