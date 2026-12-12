namespace Devlane.Api.Contracts.Issues;

/// <summary>Body thêm người nhận.</summary>
public sealed class AddAssigneeRequest
{
    public Guid? AssigneeId { get; init; }
}
