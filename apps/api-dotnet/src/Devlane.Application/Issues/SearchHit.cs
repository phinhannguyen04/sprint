using Devlane.Domain.Common;

namespace Devlane.Application.Issues;

public sealed class SearchHit
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public Guid? ProjectId { get; set; }
    public string? ProjectIdentifier { get; set; }
    public int? SequenceId { get; set; }

    /// <summary>Chuyển kết quả tìm kiếm thành object JSON.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        IssueJson.Put(d, "project_id", ProjectId);
        IssueJson.Put(d, "project_identifier", ProjectIdentifier);
        if (SequenceId is not null)
        {
            d["sequence_id"] = SequenceId;
        }
        return d;
    }
}
