namespace Devlane.Application.ViewsPages;

public sealed class ListPagesOpts
{
    public bool? Archived;
    public Guid? ParentId;
    public Guid? OwnerId;
    public string Search = "";
    public bool OnlyRoots;
}
