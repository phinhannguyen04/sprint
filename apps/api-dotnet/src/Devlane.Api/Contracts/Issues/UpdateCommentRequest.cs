namespace Devlane.Api.Contracts.Issues;

/// <summary>Body sửa bình luận.</summary>
public sealed class UpdateCommentRequest
{
    public string? Comment { get; init; }
}
