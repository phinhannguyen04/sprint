namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body xử lý một mục intake.</summary>
public sealed class IntakeActionRequest
{
    public string? Action { get; init; }
    public string? SnoozedTill { get; init; }
    public string? DuplicateToId { get; init; }
}
