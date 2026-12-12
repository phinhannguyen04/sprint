using Devlane.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers;

/// <summary>Lớp gốc của các controller API.</summary>
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON dạng {"error": ...} với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
}
