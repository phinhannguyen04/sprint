namespace Devlane.Domain.Issues;

public sealed class IssueRelationRow
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public Guid RelatedIssueId { get; set; }
    public string RelationType { get; set; } = "relates_to";
}
