using System.Text.Json.Nodes;
using Devlane.Api.Auth;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Auth;
using Devlane.Api.Contracts.Workspaces;
using Devlane.Application.Auth;
using Devlane.Application.Instance;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers;

public abstract class CoreControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON dạng {"error": ...} với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => Results.Json(new { error = msg }, statusCode: status);
    // Go maps NotFound and Forbidden to 404 on reads so workspace existence is not leaked.
    /// <summary>Chạy một thao tác và chuyển lỗi workspace thành phản hồi HTTP.</summary>
    protected static async Task<IResult> Ws(Func<Task<IResult>> action, string failMsg)
    {
        try
        {
            return await action();
        }
        catch (WorkspaceException e) when (e.Code is WsError.NotFound or WsError.Forbidden)
        {
            return Err(404, "Workspace not found");
        }
        catch (WorkspaceException e) when (e.Code == WsError.SlugInvalid)
        {
            return Err(400, "Invalid slug");
        }
        catch (WorkspaceException e) when (e.Code == WsError.SlugTaken)
        {
            return Err(409, "Slug already in use");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Err(500, failMsg);
        }
    }
    /// <summary>Tạo tuỳ chọn cho cookie phiên.</summary>
    protected static CookieOptions CookieOpts(HttpContext ctx, TimeSpan? maxAge) => new()
    {
        Path = "/",
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        MaxAge = maxAge,
    };
    // Same JSON keys as Go userResponse (snake_case).
    /// <summary>Chuyển người dùng thành object JSON trả về client.</summary>
    protected static Dictionary<string, object?> UserResponse(User u) => new()
    {
        ["id"] = u.Id.ToString(),
        ["email"] = u.Email,
        ["username"] = u.Username,
        ["first_name"] = u.FirstName ?? "",
        ["last_name"] = u.LastName ?? "",
        ["display_name"] = u.DisplayName ?? "",
        ["avatar"] = u.Avatar ?? "",
        ["cover_image"] = u.CoverImage ?? "",
        ["is_active"] = u.IsActive,
        ["is_onboarded"] = u.IsOnboarded,
        ["is_password_autoset"] = u.IsPasswordAutoset,
        ["date_joined"] = u.DateJoined,
        ["created_at"] = u.CreatedAt,
        ["updated_at"] = u.UpdatedAt,
        ["user_timezone"] = u.UserTimezone,
    };
}
