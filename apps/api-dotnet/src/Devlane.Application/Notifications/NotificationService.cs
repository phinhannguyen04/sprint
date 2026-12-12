using Devlane.Application.Realtime;
using Devlane.Application.Workspaces;
using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>
/// Port of the read side of service.NotificationService, plus <see cref="EmitAsync"/> for other features to create inbox rows
/// (preference-gated, pushes a realtime "notification" event).
/// </summary>
public sealed class NotificationService(INotificationStore ns, INotifPrefStore prefs, WorkspaceService wss, IRealtimeHub hub)
{
    private async Task<Guid?> WorkspaceIdAsync(string slug, Guid userId, CancellationToken ct)
    {
        if (slug == "") return null;
        try { return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id; }
        catch (WorkspaceException) { throw new NotifException(NotifError.Forbidden); }
    }

    public async Task<IReadOnlyList<Notification>> ListAsync(string slug, Guid userId, NotifListOpts o, CancellationToken ct) =>
        await ns.ListByReceiverAsync(userId, await WorkspaceIdAsync(slug, userId, ct), o, ct);

    public async Task<(long Total, long Mentions)> UnreadCountAsync(string slug, Guid userId, CancellationToken ct) =>
        await ns.CountUnreadAsync(userId, await WorkspaceIdAsync(slug, userId, ct), ct);

    public async Task MarkAllReadAsync(string slug, Guid userId, CancellationToken ct) =>
        await ns.MarkAllReadAsync(userId, await WorkspaceIdAsync(slug, userId, ct), ct);

    /// <summary>Loads the notification and verifies the caller is its receiver. Missing row => plain exception (Go: 500).</summary>
    private async Task OwnedAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var n = await ns.GetByIdAsync(id, ct) ?? throw new InvalidOperationException("notification not found");
        if (n.ReceiverId != userId) throw new NotifException(NotifError.Forbidden);
    }

    public async Task MarkReadAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.MarkReadAsync(id, u, ct); }
    public async Task MarkUnreadAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.MarkUnreadAsync(id, u, ct); }
    public async Task ArchiveAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.ArchiveAsync(id, u, ct); }
    public async Task UnarchiveAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.UnarchiveAsync(id, u, ct); }
    public async Task UnsnoozeAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.UnsnoozeAsync(id, u, ct); }

    public async Task SnoozeAsync(Guid id, Guid u, DateTime until, CancellationToken ct)
    {
        if (until <= DateTime.UtcNow) throw new NotifException(NotifError.InvalidSnooze);
        await OwnedAsync(id, u, ct);
        await ns.SnoozeAsync(id, u, until, ct);
    }

    /// <summary>
    /// For other features: inserts one notification per receiver whose preference (resolved project -> workspace -> account) allows
    /// <paramref name="template"/>.Sender on the in-app channel, then pushes a realtime event. Never throws on the actor's own row
    /// (actor is excluded).
    /// </summary>
    public async Task EmitAsync(IEnumerable<Guid> receivers, Notification template, CancellationToken ct = default)
    {
        var rows = new List<Notification>();
        foreach (var r in receivers.Distinct().Where(r => r != Guid.Empty && r != template.TriggeredById))
        {
            var pref = await prefs.ResolveAsync(r, template.WorkspaceId, template.ProjectId, ct) ?? new NotifPref();
            if (!pref.Allows(template.Sender ?? "", false)) continue;
            rows.Add(new Notification
            {
                Id = Guid.NewGuid(),
                Title = template.Title,
                Message = template.Message,
                Sender = template.Sender,
                ReceiverId = r,
                WorkspaceId = template.WorkspaceId,
                ProjectId = template.ProjectId,
                TriggeredById = template.TriggeredById,
                EntityIdentifier = template.EntityIdentifier,
                EntityName = template.EntityName,
            });
        }
        if (rows.Count == 0) return;
        await ns.CreateManyAsync(rows, ct);
        foreach (var r in rows) hub.Publish(r.ReceiverId, new RealtimeEvent("notification", r.WorkspaceId));
    }

    public Task DeleteByEntityAsync(Guid entityId, CancellationToken ct = default) => ns.DeleteByEntityAsync(entityId, ct);
}
