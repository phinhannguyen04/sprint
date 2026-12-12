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

[ApiController]
[Authorize]
public sealed class CurrentUserController(
    IInstanceSettings instanceSettings
) : CoreControllerBase
{
    /// <summary>API: lấy thông tin người dùng đang đăng nhập.</summary>
    [HttpGet("api/users/me/")]
    public async Task<IResult> GetMe()
    {
        var u = HttpContext.GetUser()!;
        var resp = UserResponse(u);
        resp["is_instance_admin"] = await instanceSettings.IsAdminAsync(u.Id, HttpContext.RequestAborted);
        return Results.Ok(resp);
    }
}
