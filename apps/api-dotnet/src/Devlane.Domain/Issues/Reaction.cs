namespace Devlane.Domain.Issues;

/// <summary>issue_reactions / comment_reactions row. <see cref="TargetId"/> is issue_id or comment_id.</summary>
public sealed class Reaction
{
    public Guid Id { get; set; }
    public Guid TargetId { get; set; }
    public string ReactionName { get; set; } = "";
    public Guid ActorId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
}
