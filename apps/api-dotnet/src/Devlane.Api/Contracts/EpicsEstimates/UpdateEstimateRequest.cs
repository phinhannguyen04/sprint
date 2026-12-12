namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body cập nhật bộ ước lượng.</summary>
public sealed class UpdateEstimateRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Type { get; init; }
    public bool? LastUsed { get; init; }
    public List<EstimatePointRequest?>? Points { get; init; }
}
