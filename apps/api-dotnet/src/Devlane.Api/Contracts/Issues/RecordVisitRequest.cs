namespace Devlane.Api.Contracts.Issues;

/// <summary>Body ghi nhận lượt truy cập.</summary>
public sealed class RecordVisitRequest
{
    public string? EntityName { get; init; }
    public Guid? EntityIdentifier { get; init; }
    public Guid? ProjectId { get; init; }
}
