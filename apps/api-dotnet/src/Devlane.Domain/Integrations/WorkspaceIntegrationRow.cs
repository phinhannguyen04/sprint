using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

public sealed class WorkspaceIntegrationRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ActorId { get; set; }
    public Guid IntegrationId { get; set; }
    public Guid? ApiTokenId { get; set; }
    public string? Metadata { get; set; }
    public string? Config { get; set; }
    public long? InstallationId { get; set; }
    public string? AccountLogin { get; set; }
    public string? AccountType { get; set; }
    public string? AccountAvatarUrl { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public string? Provider { get; set; }

    /// <summary>Go json shape. Secrets inside config (the encrypted Slack bot token) are never returned.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["workspace_id"] = WorkspaceId, ["actor_id"] = ActorId, ["integration_id"] = IntegrationId };
        IntegrationJson.Put(d, "api_token_id", ApiTokenId);
        IntegrationJson.PutObj(d, "metadata", IntegrationJson.Obj(Metadata));
        var cfg = IntegrationJson.Obj(Config);
        if (cfg is not null)
        {
            cfg.Remove("bot_token");
            IntegrationJson.PutObj(d, "config", cfg);
        }
        if (InstallationId is not null)
        {
            d["installation_id"] = InstallationId;
        }
        IntegrationJson.Put(d, "account_login", AccountLogin);
        IntegrationJson.Put(d, "account_type", AccountType);
        IntegrationJson.Put(d, "account_avatar_url", AccountAvatarUrl);
        if (SuspendedAt is not null)
        {
            d["suspended_at"] = IntegrationJson.U(SuspendedAt);
        }
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        IntegrationJson.Put(d, "provider", Provider);
        return d;
    }
}
