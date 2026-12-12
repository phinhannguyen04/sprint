using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Integrations;

/// <summary>Body liên kết kênh Slack.</summary>
public sealed class LinkSlackChannelRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? ChannelId { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? ChannelName { get; init; }
}
