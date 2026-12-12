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
