using System.Globalization;
using Devlane.Api.Common;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Issues;

public abstract class IssuesControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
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
    /// <summary>Trả về phản hồi 200 với dữ liệu.</summary>
    protected static IResult Ok(Dictionary<string, object?> d) => Results.Ok(d);
    /// <summary>Chuyển danh sách sang JSON và trả về 200.</summary>
    protected static IResult JsonList<T>(IEnumerable<T> xs, Func<T, Dictionary<string, object?>> f) => Results.Ok(xs.Select(f).ToList());
    /// <summary>Phân tích project id và issue id, trả về lỗi 400 nếu sai.</summary>
    protected static bool Ids(string projectId, string pk, out Guid pid, out Guid iid, out IResult? err, string pkErr = "Invalid issue ID")
    {
        iid = Guid.Empty;
        if (!Guid.TryParse(projectId, out pid))
        {
            err = Err(400, "Invalid project ID");
            return false;
        }
        if (!Guid.TryParse(pk, out iid))
        {
            err = Err(400, pkErr);
            return false;
        }
        err = null;
        return true;
    }
    /// <summary>Đọc danh sách issue_ids từ body cho thao tác hàng loạt.</summary>
    protected static async Task<(List<Guid>? Ids, Body? Body)> BulkIds(HttpContext c)
    {
        try
        {
            var b = await Body.ReadAsync(c);
            var ids = b?.UuidList("issue_ids");
            return ids is { Count: > 0 } ? (ids, b) : (null, b);
        }
        catch (BadBody)
        {
            return (null, null);
        }
    }
}
