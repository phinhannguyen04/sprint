namespace Devlane.Application.Issues;

public enum IssueError
{
    /// <summary>Workspace/project access failed (Go ErrProjectForbidden / ErrProjectNotFound).</summary>
    Denied,
    IssueNotFound,
    CommentNotFound,
    AttachmentNotFound,
    PageNotFound,
    InvalidState,
    InvalidLabel,
    InvalidParent,
    InvalidAssignee,
    InvalidPriority,
    EpicHasChildren,
    MoveSameProject,
    ReactionExists,
    StorageNotConfigured,
    /// <summary>Workspace access failed (Go ErrWorkspaceNotFound / ErrWorkspaceForbidden).</summary>
    WorkspaceDenied,
}
