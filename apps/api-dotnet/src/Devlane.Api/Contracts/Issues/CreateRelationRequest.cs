namespace Devlane.Api.Contracts.Issues;

/// <summary>Body tạo quan hệ.</summary>
public sealed class CreateRelationRequest
{
    public string? RelationType { get; init; }
    public List<Guid>? Issues { get; init; }
}
