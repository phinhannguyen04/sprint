using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body chuyển trang sang project khác.</summary>
public sealed class MovePageRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? TargetProjectId { get; init; }
}
