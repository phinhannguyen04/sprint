using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Body tham gia project bằng token.</summary>
public sealed class JoinProjectRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Token { get; init; }
}
