using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

public sealed class IntegrationRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Provider { get; set; } = "";
    public int Network { get; set; }
    public string? Description { get; set; }
    public string? Author { get; set; }
    public string? WebhookUrl { get; set; }
    public string? RedirectUrl { get; set; }
    public string? Metadata { get; set; }
    public bool Verified { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển tích hợp thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["title"] = Title, ["provider"] = Provider, ["network"] = Network };
        IntegrationJson.PutObj(d, "description", IntegrationJson.Obj(Description));
        IntegrationJson.Put(d, "author", Author);
        IntegrationJson.Put(d, "webhook_url", WebhookUrl);
        IntegrationJson.Put(d, "redirect_url", RedirectUrl);
        IntegrationJson.PutObj(d, "metadata", IntegrationJson.Obj(Metadata));
        d["verified"] = Verified;
        IntegrationJson.Put(d, "avatar_url", AvatarUrl);
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
