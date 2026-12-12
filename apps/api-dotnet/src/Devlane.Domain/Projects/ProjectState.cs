namespace Devlane.Domain.Projects;

/// <summary>State (bảng "states"; cột "group" và "default" là từ khoá của Oracle nên phải đặt trong ngoặc kép).</summary>
public sealed class ProjectState
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Color { get; set; } = "";
    public string? Slug { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public double Sequence { get; set; } = 65535;
    public string? Group { get; set; } = "backlog";
    public bool Default { get; set; }
}
