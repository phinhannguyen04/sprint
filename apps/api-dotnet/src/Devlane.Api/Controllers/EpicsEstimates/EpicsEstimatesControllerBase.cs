using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.EpicsEstimates;

/// <summary>Epics (is_epic work items), estimate systems, project intake (triage inbox) and backlog-refinement planning poker.</summary>
public abstract class EpicsEstimatesControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult Bad(string msg, string? detail = null) => Results.Json(new { error = msg, detail }, statusCode: 400);
    /// <summary>Chạy một action và chuyển ngoại lệ thành phản hồi HTTP.</summary>
    protected static async Task<IResult> Run(HttpContext c, string fail, Func<Task<IResult>> f)
    {
        try
        {
            return await f();
        }
        catch (BadBody b)
        {
            return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400);
        }
        catch (EeException e)
        {
            return Err(e.Status, e.Message);
        }
        catch (ProjectException)
        {
            return Err(404, "Not found");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("EpicsEstimates").LogError(ex, "{Fail}", fail);
            return Err(500, fail);
        }
    }
    /// <summary>Phân tích chuỗi thành Guid.</summary>
    protected static bool Parse(string s, out Guid g) => Guid.TryParse(s, out g);
    /// <summary>Lấy một Guid tuỳ chọn từ body, ném lỗi nếu sai định dạng.</summary>
    protected static Guid? GuidOf(Body b, string key)
    {
        var s = b.Str(key);
        if (s is null)
        {
            return null;
        }
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", $"invalid UUID for field {key}");
    }
    /// <summary>Lấy danh sách Guid từ body, null nếu không gửi.</summary>
    protected static List<Guid>? GuidList(Body b, string key)
    {
        if (!b.Present(key))
        {
            return null;
        }
        if (b.Root.GetProperty(key).ValueKind != JsonValueKind.Array)
        {
            throw new BadBody("Invalid request", $"json: cannot unmarshal into field {key} of type []uuid.UUID");
        }
        var list = new List<Guid>();
        foreach (var el in b.Root.GetProperty(key).EnumerateArray())
        {
            list.Add(el.ValueKind == JsonValueKind.String && Guid.TryParse(el.GetString(), out var g) ? g : throw new BadBody("Invalid request", $"invalid UUID in field {key}"));
        }
        return list;
    }
    /// <summary>Đọc danh sách điểm ước lượng từ body, null nếu không gửi.</summary>
    protected static List<EstimatePointInput>? Points(Body b)
    {
        if (!b.Present("points"))
        {
            return null;
        }
        var el = b.Root.GetProperty("points");
        if (el.ValueKind != JsonValueKind.Array)
        {
            throw new BadBody("Invalid request", "json: cannot unmarshal into field points of type []estimatePointBody");
        }
        var list = new List<EstimatePointInput>();
        foreach (var p in el.EnumerateArray())
        {
            if (p.ValueKind != JsonValueKind.Object)
            {
                throw new BadBody("Invalid request", "json: cannot unmarshal into field points of type estimatePointBody");
            }
            var pb = new Body(p);
            list.Add(new EstimatePointInput(pb.Int("key") ?? 0, pb.Str("value") ?? "", pb.Str("description") ?? ""));
        }
        return list;
    }
    /// <summary>Đọc body JSON bắt buộc.</summary>
    protected static async Task<Body> RequireBodyAsync(HttpContext c)
    {
        var b = await Body.ReadAsync(c);
        return b ?? throw new BadBody("Invalid request", "invalid JSON");
    }
    /// <summary>Lấy trường name bắt buộc từ body.</summary>
    protected static string RequiredName(Body b)
    {
        var n = b.Str("name");
        return string.IsNullOrEmpty(n) ? throw new BadBody("Invalid request", "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag") : n;
    }
    protected const string PokerFailed = "Planning poker request failed";
    /// <summary>Khung chung cho action poker: kiểm tra id rồi gọi service.</summary>
    protected static Task<IResult> Go(HttpContext c, string slug, string projectId, string pk, Func<PokerService, Guid, Guid, Guid, Task<Dictionary<string, object?>>> f) =>
        Run(c, PokerFailed, async () =>
        {
            if (!Parse(projectId, out var p))
            {
                return Err(400, "Invalid project id");
            }
            if (!Parse(pk, out var i))
            {
                return Err(400, "Invalid issue id");
            }
            return Results.Ok(await f(c.RequestServices.GetRequiredService<PokerService>(), p, i, c.Me().Id));
        });
    /// <summary>Lấy trường value bắt buộc từ body.</summary>
    protected static async Task<string> ValueAsync(HttpContext c)
    {
        var body = await Body.ReadAsync(c);
        var v = body?.TryStr("value");
        return string.IsNullOrEmpty(v) ? throw new BadBody("Invalid request") : v;
    }
    /// <summary>Chuyển tham số trạng thái thành danh sách mã trạng thái intake.</summary>
    protected static int[]? StatusFilter(string? v) => v switch
    {
        "pending" => [IntakeStatus.Pending],
        "snoozed" => [IntakeStatus.Snoozed],
        "accepted" => [IntakeStatus.Accepted],
        "declined" => [IntakeStatus.Declined],
        "duplicate" => [IntakeStatus.Duplicate],
        _ => null,
    };
}
