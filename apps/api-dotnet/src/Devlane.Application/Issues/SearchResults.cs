namespace Devlane.Application.Issues;

public sealed class SearchResults
{
    public List<SearchHit> Issue { get; } = [];
    public List<SearchHit> Epic { get; } = [];
    public List<SearchHit> Cycle { get; } = [];
    public List<SearchHit> Module { get; } = [];
    public List<SearchHit> View { get; } = [];
    public List<SearchHit> Page { get; } = [];
    public List<SearchHit> Project { get; } = [];

    /// <summary>Chuyển toàn bộ kết quả tìm kiếm thành object JSON theo nhóm.</summary>
    public Dictionary<string, object?> ToJson() => new()
    {
        ["issue"] = Issue.Select(h => h.ToJson()).ToList(),
        ["epic"] = Epic.Select(h => h.ToJson()).ToList(),
        ["cycle"] = Cycle.Select(h => h.ToJson()).ToList(),
        ["module"] = Module.Select(h => h.ToJson()).ToList(),
        ["view"] = View.Select(h => h.ToJson()).ToList(),
        ["page"] = Page.Select(h => h.ToJson()).ToList(),
        ["project"] = Project.Select(h => h.ToJson()).ToList(),
    };
}
