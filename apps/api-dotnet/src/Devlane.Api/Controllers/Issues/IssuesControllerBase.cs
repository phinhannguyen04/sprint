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
    protected static readonly (IssueError, int, string)[] None = [];
    /// <summary>Chạy một action và chuyển lỗi issue thành phản hồi theo bảng ánh xạ.</summary>
    protected static async Task<IResult> Run(HttpContext c, Func<Task<IResult>> f, string fail, params (IssueError Code, int Status, string Msg)[] map)
    {
        try
        {
            return await f();
        }
        catch (BadBody b)
        {
            return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400);
        }
        catch (IssueException e)
        {
            foreach (var m in map)
            {
                if (m.Code == e.Code)
                {
                    return Err(m.Status, m.Msg);
                }
            }
            return Err(500, fail);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Issues").LogError(ex, "{Fail}", fail);
            return Err(500, fail);
        }
    }
    /// <summary>Bảng ánh xạ các lỗi không tìm thấy sang 404.</summary>
    protected static (IssueError, int, string)[] Nf(string msg) => [(IssueError.Denied, 404, msg), (IssueError.IssueNotFound, 404, msg)];
    protected static (IssueError, int, string)[] Invalid =>
    [
        (IssueError.InvalidState, 400, "invalid state for project"), (IssueError.InvalidLabel, 400, "invalid label for project"),
        (IssueError.InvalidParent, 400, "invalid parent for project"), (IssueError.InvalidAssignee, 400, "assignee is not a workspace member"),
        (IssueError.InvalidPriority, 400, "invalid priority"),
    ];
    /// <summary>Gộp nhiều bảng ánh xạ lỗi.</summary>
    protected static (IssueError, int, string)[] Cat(params (IssueError, int, string)[][] parts) => parts.SelectMany(p => p).ToArray();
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
    protected static readonly (IssueError, int, string)[] CommentNf = [(IssueError.Denied, 404, "Not found"), (IssueError.CommentNotFound, 404, "Not found")];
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
