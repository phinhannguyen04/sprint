using Devlane.Application.Common;
using Devlane.Application.Email;
using Devlane.Application.Messaging;
using Devlane.Application.WorkspaceExtras;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Integrations;

public sealed class QueueInviteMailer(IQueuePublisher queue, IMailSender mail, AppConfig cfg, ILogger<QueueInviteMailer> log) : IInviteMailer
{
    /// <inheritdoc />
    public async Task SendWorkspaceInviteAsync(WorkspaceInvite invite, Workspace workspace, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(cfg.AppBaseUrl))
        {
            // Chỉ gửi khi đã cấu hình địa chỉ gốc của ứng dụng.
        }
        var link = cfg.AppBaseUrl.TrimEnd('/') + "/invite?token=" + invite.Token;
        var name = string.IsNullOrEmpty(workspace.Name) ? workspace.Slug : workspace.Name;
        var p = new SendEmailPayload
        {
            To = invite.Email,
            Subject = $"You're invited to join {name} on Devlane",
            Body = $"You have been invited to join the workspace \"{name}\" on Devlane.\n\nAccept your invitation by visiting:\n{link}\n\nIf you don't have an account yet, you can sign up at the same link.\n",
            Kind = "workspace_invite",
            InviteUrl = link,
            Extra = new Dictionary<string, string> { ["workspace_slug"] = workspace.Slug, ["invite_id"] = invite.Id.ToString() },
        };
        if (queue.Enabled && await queue.PublishSendEmailAsync(p, ct))
        {
            return;
        }
        // Broker down: best-effort direct send without blocking the request.
        _ = Task.Run(async () =>
        {
            try
            {
                await mail.SendAsync(p.To, p.Subject, p.Body);
            }
            catch (Exception e)
            {
                MailLog.Failed(log, p.To, p.Subject, p.InviteUrl, e);
            }
        });
    }
}
