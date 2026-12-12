using System.Text.Json.Nodes;

namespace Devlane.Application.Integrations;

public interface ISlackClient
{
    Task<JsonObject> AuthTestAsync(string token, CancellationToken ct);
    Task<JsonObject> ListChannelsAsync(string token, CancellationToken ct);
    /// <summary>Exchanges an OAuth code for a bot access token.</summary>
    Task<string> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct);
}
