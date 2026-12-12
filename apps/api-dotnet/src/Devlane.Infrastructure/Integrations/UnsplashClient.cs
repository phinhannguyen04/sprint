using System.Text.Json.Nodes;
using Devlane.Application.Common.Interfaces;

namespace Devlane.Infrastructure.Integrations;

public sealed class UnsplashClient : IUnsplashClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <inheritdoc />
    public async Task<(bool Success, JsonObject? Body)> SearchPhotosAsync(string query, string accessKey, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.unsplash.com/search/photos?query=" + Uri.EscapeDataString(query) + "&per_page=20");
        req.Headers.TryAddWithoutValidation("Authorization", "Client-ID " + accessKey);
        using var resp = await Http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
        {
            return (false, null);
        }
        return (true, await resp.Content.ReadFromJsonAsync<JsonObject>(ct));
    }
}
