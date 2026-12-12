using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

public sealed class GithubRepositoryRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Url { get; set; }
    public string? Config { get; set; }
    public long RepositoryId { get; set; }
    public string Owner { get; set; } = "";
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển repository GitHub thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        IntegrationJson.Put(d, "url", Url);
        IntegrationJson.PutObj(d, "config", IntegrationJson.Obj(Config));
        d["repository_id"] = RepositoryId;
        d["owner"] = Owner;
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
