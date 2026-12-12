using Devlane.Application.Common;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Workspaces;

/// <summary>Chuyển entity của Workspaces thành dữ liệu trả về.</summary>
public static class WorkspacesResponseMappings
{
    /// <summary>Dữ liệu trả về của bản ghi thành viên.</summary>
    public static MemberRowResponse ToResponse(this MemberRow e) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        MemberId = e.MemberId,
        Role = e.Role,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };

    /// <summary>Dữ liệu trả về của workspace.</summary>
    public static WorkspaceResponse ToResponse(this Workspace e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Slug = e.Slug,
        CreatedAt = e.CreatedAt,
        UpdatedAt = e.UpdatedAt,
        OwnerId = e.OwnerId,
        Timezone = e.Timezone,
        Logo = ResponseValues.Text(e.Logo),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        OrganizationSize = ResponseValues.Text(e.OrganizationSize),
        BackgroundColor = ResponseValues.Text(e.BackgroundColor),
    };

    /// <summary>Dữ liệu trả về của lời mời vào workspace.</summary>
    public static WorkspaceInviteResponse ToResponse(this WorkspaceInvite e) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        Email = e.Email,
        Accepted = e.Accepted,
        Token = e.Token,
        Message = ResponseValues.Text(e.Message),
        RespondedAt = ResponseValues.Utc(e.RespondedAt),
        Role = e.Role,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của thành viên workspace.</summary>
    public static WorkspaceMemberResponse ToResponse(this WorkspaceMember e) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        MemberId = e.MemberId,
        Role = e.Role,
        CreatedAt = e.CreatedAt,
        UpdatedAt = e.UpdatedAt,
        MemberDisplayName = ResponseValues.Text(e.MemberDisplayName),
        MemberEmail = e.MemberEmail,
        MemberAvatar = ResponseValues.Text(e.MemberAvatar),
    };
}
