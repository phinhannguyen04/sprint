using System.Text.Json;

namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body cập nhật cycle. Ngày không gửi thì giữ nguyên, null hoặc rỗng thì xoá.</summary>
public sealed class UpdateCycleRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Status { get; init; }
    public JsonElement StartDate { get; init; }
    public JsonElement EndDate { get; init; }
}
