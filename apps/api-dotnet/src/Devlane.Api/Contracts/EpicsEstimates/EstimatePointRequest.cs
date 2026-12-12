namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Một điểm trong body bộ ước lượng.</summary>
public sealed class EstimatePointRequest
{
    public int? Key { get; init; }
    public string? Value { get; init; }
    public string? Description { get; init; }
}
