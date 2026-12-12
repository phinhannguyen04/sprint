using System.Text.Json;

namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body cập nhật thông tin trang.</summary>
public sealed class UpdatePageRequest
{
    public string? Name { get; init; }
    public short? Access { get; init; }
    public string? ParentId { get; init; }
    public bool? ClearParent { get; init; }
    public JsonElement LogoProps { get; init; }
}
