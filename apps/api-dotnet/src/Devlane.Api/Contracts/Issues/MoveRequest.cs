using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Issues;

/// <summary>Body chuyển sang project khác.</summary>
public sealed class MoveRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? TargetProjectId { get; init; }
}
