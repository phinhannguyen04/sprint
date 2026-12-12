using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Issues;

/// <summary>Body cập nhật liên kết issue.</summary>
public sealed class UpdateIssueLinkRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Title { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Url { get; init; }
}
