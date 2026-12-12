using System.Globalization;
using Devlane.Api.Common;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Issues;

public abstract class IssuesControllerBase : ApiControllerBase
{
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult Detail(string error, string? detail) => Results.Json(new { error, detail }, statusCode: 400);
    /// <summary>Đọc tham số phân trang limit và offset.</summary>
    protected static (int Limit, int Offset) Paging(HttpContext c)
    {
        _ = int.TryParse(c.Request.Query["limit"], out var limit);
        _ = int.TryParse(c.Request.Query["offset"], out var offset);
        if (c.Request.Query["limit"].Count == 0)
        {
            limit = 50;
        }
        if (limit <= 0 || limit > 100)
        {
            limit = 50;
        }
        return (limit, offset);
    }
    /// <summary>Chuyển danh sách sang JSON và trả về 200.</summary>
    protected static IResult JsonList<T>(IEnumerable<T> xs, Func<T, object> f) => Results.Ok(xs.Select(f).ToList());
}
