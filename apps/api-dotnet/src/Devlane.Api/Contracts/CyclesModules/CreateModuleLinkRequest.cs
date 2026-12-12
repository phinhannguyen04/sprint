namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body tạo liên kết module.</summary>
public sealed class CreateModuleLinkRequest
{
    public string? Title { get; init; }
    public string? Url { get; init; }
}
