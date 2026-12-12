using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.ViewsPages;
using Devlane.Domain.Users;
using Devlane.Domain.ViewsPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.ViewsPages;

public abstract class ViewsPagesControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
    protected const string RequiredName = "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag";
    /// <summary>Trả về lỗi 400 khi JSON không hợp lệ.</summary>
    protected static IResult BadJson() => Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
    /// <summary>Chạy một action và chuyển lỗi view/page thành phản hồi HTTP.</summary>
    protected static async Task<IResult> Run(ILogger log, Func<Task<IResult>> f, string fail, bool projectNotFound404 = false)
    {
        try
        {
            return await f();
        }
        catch (BadBody b)
        {
            return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400);
        }
        catch (VpException e)
        {
            switch (e.Code)
            {
                case VpError.Forbidden:
                case VpError.ViewNotFound:
                case VpError.PageNotFound:
                    return Err(404, "Not found");
                case VpError.ProjectNotFound:
                    return projectNotFound404 ? Err(404, "Not found") : Err(500, fail);
                case VpError.PageReadOnly:
                    return Err(403, "No permission to edit this page");
                case VpError.PageLocked:
                    return Err(409, "Page is locked");
                case VpError.PageArchived:
                    return Err(409, "Page is archived");
                case VpError.PageNotArchived:
                    return Err(409, "Page must be archived before deletion");
                case VpError.PageBadParent:
                    return Err(400, "Invalid parent page");
                case VpError.PageBadRequest:
                    return Err(400, "Invalid request");
                case VpError.PageSameProject:
                    return Err(400, "Page is already in that project");
                case VpError.PageMoveConflict:
                    return Err(409, "The page changed while moving. Try again.");
                default:
                    return Err(500, fail);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "viewspages: {Fail}", fail);
            return Err(500, fail);
        }
    }
    /// <summary>Chuyển danh sách sang JSON và trả về 200.</summary>
    protected static IResult List<T>(IEnumerable<T> xs, Func<T, Dictionary<string, object?>> f) => Results.Ok(xs.Select(f).ToList());
    /// <summary>Lấy một Guid tuỳ chọn từ body, ném lỗi nếu sai định dạng.</summary>
    protected static Guid? OptGuid(Body b, string key)
    {
        var s = b.Str(key);
        if (s is null)
        {
            return null;
        }
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", $"invalid UUID for field {key}");
    }
    /// <summary>Đọc một object từ body, sai kiểu thì trả về null.</summary>
    protected static JsonObject? Lenient(Body b, string k)
    {
        try
        {
            return b.Obj(k);
        }
        catch (BadBody)
        {
            return null;
        }
    }
    /// <summary>Lấy một Guid từ query string, null nếu không hợp lệ.</summary>
    protected static Guid? QueryGuid(HttpContext c, string k) => Guid.TryParse(c.Request.Query[k].ToString(), out var g) ? g : null;
}
