namespace Devlane.Api.Contracts.Issues;

/// <summary>Body khởi tạo file đính kèm.</summary>
public sealed class CreateAttachmentRequest
{
    public string? Name { get; init; }
    public double? Size { get; init; }
    public string? Type { get; init; }
}
