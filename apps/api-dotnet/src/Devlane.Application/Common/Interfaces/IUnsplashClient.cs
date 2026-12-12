using System.Text.Json.Nodes;

namespace Devlane.Application.Common.Interfaces;

public interface IUnsplashClient
{
    /// <summary>Success is false when Unsplash answers with a non-success status.</summary>
    Task<(bool Success, JsonObject? Body)> SearchPhotosAsync(string query, string accessKey, CancellationToken ct);
}
