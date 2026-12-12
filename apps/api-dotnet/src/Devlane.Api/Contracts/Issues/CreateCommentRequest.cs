namespace Devlane.Api.Contracts.Issues;

/// <summary>Body tạo bình luận.</summary>
public sealed class CreateCommentRequest
{
    public string? Comment { get; init; }
    public string? Access { get; init; }
}
