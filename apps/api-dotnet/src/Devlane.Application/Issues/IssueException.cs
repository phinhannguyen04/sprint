namespace Devlane.Application.Issues;

public sealed class IssueException(IssueError code) : Exception(Msg(code))
{
    public IssueError Code { get; } = code;

    /// <summary>Trả về thông điệp tương ứng với mã lỗi issue.</summary>
    private static string Msg(IssueError c) => c switch
    {
        IssueError.InvalidState => "invalid state for project",
        IssueError.InvalidLabel => "invalid label for project",
        IssueError.InvalidParent => "invalid parent for project",
        IssueError.InvalidAssignee => "assignee is not a workspace member",
        IssueError.InvalidPriority => "invalid priority",
        IssueError.IssueNotFound => "issue not found",
        IssueError.CommentNotFound => "comment not found",
        IssueError.AttachmentNotFound => "attachment not found",
        IssueError.ReactionExists => "reaction already exists",
        _ => c.ToString(),
    };
}
