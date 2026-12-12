using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>SlackLinkStore</c> in Devlane.Infrastructure.</summary>
public interface ISlackLinkStore
{
    Task<SlackChannelLinkRow?> GetByProjectAsync(Guid projectId, CancellationToken ct);

    Task SoftDeleteAsync(Guid projectId, CancellationToken ct);

    Task<SlackChannelLinkRow> CreateAsync(SlackChannelLinkRow l, CancellationToken ct);

    Task UpdateEventsAsync(Guid id, string eventsJson, Guid actorId, CancellationToken ct);
}
