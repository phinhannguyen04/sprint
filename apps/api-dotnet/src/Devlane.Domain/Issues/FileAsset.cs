namespace Devlane.Domain.Issues;

public sealed class FileAsset
{
    public Guid Id { get; set; }
    public string Asset { get; set; } = "";
    public string? Attributes { get; set; }
    public double AssetSize { get; set; }
    public bool IsUploaded { get; set; }
    public Guid? IssueId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? WorkspaceId { get; set; }

    /// <summary>Lấy tên file từ thuộc tính JSON, null nếu không có.</summary>
    public string? Name()
    {
        if (string.IsNullOrWhiteSpace(Attributes))
        {
            return null;
        }
        try
        {
            return System.Text.Json.Nodes.JsonNode.Parse(Attributes) is System.Text.Json.Nodes.JsonObject o && o["name"] is { } n ? n.GetValue<string>() : null;
        }
        catch
        {
            return null;
        }
    }
}
