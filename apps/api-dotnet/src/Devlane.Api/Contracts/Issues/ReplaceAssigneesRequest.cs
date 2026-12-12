namespace Devlane.Api.Contracts.Issues;

/// <summary>Body thay toàn bộ người nhận.</summary>
public sealed class ReplaceAssigneesRequest
{
    public List<Guid>? AssigneeIds { get; init; }
}
