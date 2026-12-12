namespace Devlane.Application.Issues;

public enum IssueError
{
    /// <summary>Không truy cập được workspace hoặc project.</summary>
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
    /// <summary>Không truy cập được workspace.</summary>
    WorkspaceDenied,
}
