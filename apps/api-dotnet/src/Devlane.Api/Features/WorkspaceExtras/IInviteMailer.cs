using Devlane.Api.Models;

namespace Devlane.Api.Features.WorkspaceExtras;

/// <summary>
/// Sends the "you're invited" email after an invitation is created (Go: queue.PublishSendEmail kind "workspace_invite").
/// The default is a no-op; the mail feature replaces it by registering its own implementation before this feature's
/// TryAdd runs, or via services.Replace.
/// </summary>
public interface IInviteMailer
{
    Task SendWorkspaceInviteAsync(WorkspaceInvite invite, Workspace workspace, CancellationToken ct);
}

public sealed class NoopInviteMailer : IInviteMailer
{
    public Task SendWorkspaceInviteAsync(WorkspaceInvite invite, Workspace workspace, CancellationToken ct) => Task.CompletedTask;
}
