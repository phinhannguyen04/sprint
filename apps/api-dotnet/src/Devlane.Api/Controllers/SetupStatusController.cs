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
[AllowAnonymous]
public sealed class SetupStatusController(
    IUserStore userStore
) : CoreControllerBase
{
    /// <summary>API: cho biết instance đã được thiết lập hay chưa.</summary>
    [HttpGet("api/instance/setup-status/")]
    public async Task<IResult> GetSetupStatus(CancellationToken ct) =>
        Results.Ok(new { setup_required = await userStore.CountAsync(ct) == 0 });
}
