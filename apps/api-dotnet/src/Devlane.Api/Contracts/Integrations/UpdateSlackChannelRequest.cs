using System.Text.Json.Nodes;

namespace Devlane.Api.Contracts.Integrations;

/// <summary>Body cập nhật sự kiện Slack.</summary>
public sealed class UpdateSlackChannelRequest
{
    public JsonObject? Events { get; init; }
}
