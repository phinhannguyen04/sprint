namespace Devlane.Application.ViewsPages;

public enum VpError
{
    /// <summary>Không có workspace, không phải thành viên, hoặc project bí mật bị ẩn (404).</summary>
    Forbidden,
    /// <summary>Project không thuộc workspace.</summary>
    ProjectNotFound,
    ViewNotFound, PageNotFound, PageLocked, PageArchived, PageReadOnly, PageNotArchived, PageBadParent, PageBadRequest, PageSameProject, PageMoveConflict,
    /// <summary>Không có sticky hoặc liên kết nhanh (hiện trả 500).</summary>
    RowMissing,
}
