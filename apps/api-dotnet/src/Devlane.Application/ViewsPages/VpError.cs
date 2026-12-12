namespace Devlane.Application.ViewsPages;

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
