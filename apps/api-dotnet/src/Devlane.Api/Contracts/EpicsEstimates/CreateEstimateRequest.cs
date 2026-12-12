namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body tạo bộ ước lượng.</summary>
public sealed class CreateEstimateRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Type { get; init; }
    public bool? LastUsed { get; init; }
    public List<EstimatePointRequest?>? Points { get; init; }
}
