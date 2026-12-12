using System.Globalization;
using System.Text;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.Analytics;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Notifications;
using Devlane.Application.Projects;
using Devlane.Application.Realtime;
using Devlane.Application.Workspaces;
using Devlane.Domain.Notifications;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Notifications;

/// <summary>Notifications inbox, workspace/project notification preferences, analytics, SSE events, 1:1 chat and health probes.</summary>
public abstract class NotificationsAnalyticsControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Er(int status, string msg) => ApiResults.Err(status, msg);
    /// <summary>Đọc body JSON thành kiểu T, null nếu không hợp lệ.</summary>
    protected static async Task<T?> Body<T>(HttpContext c) where T : class
    {
        try
        {
            return await c.Request.ReadFromJsonAsync<T>(c.RequestAborted);
        }
        catch (Exception e) when (e is JsonException or BadHttpRequestException or InvalidOperationException)
        {
            return null;
        }
    }
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult Invalid(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);
    /// <summary>Escape một ô CSV và chặn công thức độc hại (CSV injection).</summary>
    protected static string CsvField(string? v)
    {
        v ??= "";
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            v = "'" + v;
        }
        bool quote = v != "" && (v == "\\." || v.Contains(',') || v.Contains('"') || v.Contains('\r') || v.Contains('\n') || v[0] == ' ');
        return quote ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
    /// <summary>Tạo phản hồi file CSV từ các dòng phân tích.</summary>
    protected static IResult Csv(string filename, string idHeader, List<ExportRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append(idHeader).Append(",Title,State,Priority,Assignee,Labels\n");
        foreach (var r in rows)
        {
            sb.Append(r.Id).Append(',').Append(CsvField(r.Name)).Append(',').Append(CsvField(r.State)).Append(',')
              .Append(CsvField(r.Priority)).Append(',').Append(CsvField(r.Assignee)).Append(',').Append(CsvField(r.Labels)).Append('\n');
        }
        return new CsvResult(filename, sb.ToString());
    }
    protected sealed class CsvResult(string filename, string content) : IResult
    {
        /// <summary>Ghi nội dung CSV ra phản hồi dưới dạng file tải về.</summary>
        public async Task ExecuteAsync(HttpContext c)
        {
            c.Response.Headers["Content-Disposition"] = $"attachment; filename=\"{filename}\"";
            c.Response.ContentType = "text/csv";
            await c.Response.WriteAsync(content, c.RequestAborted);
        }
    }
    /// <summary>Shared shape of the single-notification actions: validate the id, apply, 204.</summary>
    protected static async Task<IResult> Op(HttpContext c, string id, Func<Guid, Guid, CancellationToken, Task> act)
    {
        if (!Guid.TryParse(id, out var nid))
        {
            return Er(400, "Invalid notification ID");
        }
        await act(nid, c.Me().Id, c.RequestAborted);
        return Results.NoContent();
    }
    public sealed record SnoozeBody(DateTimeOffset? Until);
    public sealed record ChatBody(string? Body);
    /// <summary>Lấy id workspace mà người gọi là thành viên.</summary>
    protected static async Task<Guid> WorkspaceForMember(WorkspaceService w, string slug, HttpContext c) =>
        (await w.GetWithRoleAsync(slug, c.Me().Id, c.RequestAborted)).Workspace.Id;
}
