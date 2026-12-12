using Devlane.Application.Common;
using Devlane.Domain.Projects;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Projects;

/// <summary>Result of a project access check: the project, its workspace, and the caller's roles.</summary>
public sealed record ProjectAccess(Project Project, Workspace Workspace, short WorkspaceRole, short? ProjectRole)
{
    public bool IsWorkspaceAdmin => WorkspaceRole >= Roles.Admin;

    /// <summary>Effective role for admin actions: workspace role if admin/owner, else project role if admin+; otherwise Forbidden.</summary>
    public short CallerAdminRole()
    {
        if (WorkspaceRole >= Roles.Admin)
        {
            return WorkspaceRole;
        }
        if (ProjectRole is { } r && r >= Roles.Admin)
        {
            return r;
        }
        throw new ServiceException<ProjectError>(ProjectError.Forbidden);
    }
}
