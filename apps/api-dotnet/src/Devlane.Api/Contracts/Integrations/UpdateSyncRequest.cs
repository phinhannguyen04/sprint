namespace Devlane.Api.Contracts.Integrations;

/// <summary>Body cập nhật cấu hình đồng bộ.</summary>
public sealed class UpdateSyncRequest
{
    public bool? AutoLink { get; init; }
    public bool? AutoCloseOnMerge { get; init; }
    public string? InProgressStateId { get; init; }
    public string? DoneStateId { get; init; }
}
