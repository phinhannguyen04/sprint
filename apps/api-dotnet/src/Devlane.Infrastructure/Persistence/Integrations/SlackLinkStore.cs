using Dapper;
using Devlane.Application.Integrations;
using Devlane.Domain.Integrations;

namespace Devlane.Infrastructure.Persistence.Integrations;

/// <summary>Liên kết giữa project và kênh Slack.</summary>
public sealed class SlackLinkStore(IDbConnectionFactory db) : ISlackLinkStore
{
    private const string Cols = @"id, workspace_integration_id, project_id, workspace_id, channel_id, channel_name, events, actor_id, created_at, updated_at,
        created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task<SlackChannelLinkRow?> GetByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<SlackChannelLinkRow>(
            $"SELECT {Cols} FROM slack_channel_links WHERE project_id = :p_proj AND deleted_at IS NULL", new { p_proj = projectId.ToString() });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE slack_channel_links SET deleted_at = :p_now WHERE project_id = :p_proj AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_proj = projectId.ToString() });
    }

    /// <inheritdoc />
    public async Task<SlackChannelLinkRow> CreateAsync(SlackChannelLinkRow l, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO slack_channel_links (id, workspace_integration_id, project_id, workspace_id, channel_id, channel_name, events, actor_id, created_by_id, updated_by_id)
              VALUES (:p_id, :p_wi, :p_proj, :p_ws, :p_ch, :p_name, :p_events, :p_actor, :p_actor, :p_actor)",
            new
            {
                p_id = l.Id.ToString(),
                p_wi = l.WorkspaceIntegrationId.ToString(),
                p_proj = l.ProjectId.ToString(),
                p_ws = l.WorkspaceId.ToString(),
                p_ch = l.ChannelId,
                p_name = l.ChannelName,
                p_events = new ClobParam(string.IsNullOrWhiteSpace(l.Events) ? "{}" : l.Events),
                p_actor = l.ActorId.ToString(),
            });
        return await c.QuerySingleAsync<SlackChannelLinkRow>($"SELECT {Cols} FROM slack_channel_links WHERE id = :p_id", new { p_id = l.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task UpdateEventsAsync(Guid id, string eventsJson, Guid actorId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE slack_channel_links SET events = :p_events, actor_id = :p_actor, updated_by_id = :p_actor, updated_at = :p_now WHERE id = :p_id",
            new { p_events = new ClobParam(eventsJson), p_actor = actorId.ToString(), p_now = DateTime.UtcNow, p_id = id.ToString() });
    }
}
