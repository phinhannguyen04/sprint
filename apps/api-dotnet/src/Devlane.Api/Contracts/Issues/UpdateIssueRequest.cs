using System.Text.Json;

namespace Devlane.Api.Contracts.Issues;

/// <summary>Body cập nhật issue. Trường không gửi thì giữ nguyên.</summary>
public sealed class UpdateIssueRequest
{
    public string? Name { get; init; }
    public string? DescriptionHtml { get; init; }
    public string? Description { get; init; }
    public string? Priority { get; init; }
    public Guid? StateId { get; init; }
    public Guid? ParentId { get; init; }
    public JsonElement StartDate { get; init; }
    public JsonElement TargetDate { get; init; }
    public List<Guid>? AssigneeIds { get; init; }
    public List<Guid>? LabelIds { get; init; }
    public bool? IsDraft { get; init; }
    public string? Type { get; init; }
    public string? EstimatePointId { get; init; }
    public double? SortOrder { get; init; }
}
