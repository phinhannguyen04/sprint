namespace Devlane.Domain.Issues;

public sealed class DescriptionVersion
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public string? DescriptionHtml { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? OwnedById { get; set; }
    public DateTime CreatedAt { get; set; }
}
