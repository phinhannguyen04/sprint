namespace Devlane.Api.Contracts.Issues;

/// <summary>Body xoá quan hệ.</summary>
public sealed class RemoveRelationRequest
{
    public string? RelationType { get; init; }
    public Guid? RelatedIssue { get; init; }
}
