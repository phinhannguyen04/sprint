using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body cập nhật epic. Trường sai kiểu được bỏ qua.</summary>
public sealed class UpdateEpicRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Name { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Priority { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Description { get; init; }
    [JsonConverter(typeof(LenientConverter<Guid?>))]
    public Guid? StateId { get; init; }
    [JsonConverter(typeof(LenientConverter<List<Guid>>))]
    public List<Guid>? AssigneeIds { get; init; }
    [JsonConverter(typeof(LenientConverter<List<Guid>>))]
    public List<Guid>? LabelIds { get; init; }
}
