using Devlane.Application.Common;
using Devlane.Domain.Instance;

namespace Devlane.Application.Instance;

/// <summary>Chuyển entity của Instance thành dữ liệu trả về.</summary>
public static class InstanceResponseMappings
{
    /// <summary>Dữ liệu trả về của quản trị viên instance.</summary>
    public static InstanceAdminResponse ToResponse(this InstanceAdminRow e) => new()
    {
        Id = e.Id,
        UserId = e.UserId,
        Role = e.Role,
        IsVerified = e.IsVerified,
        CreatedAt = e.CreatedAt,
        UpdatedAt = e.UpdatedAt,
        UserEmail = e.UserEmail,
        UserDisplayName = ResponseValues.Text(e.UserDisplayName),
    };
}
