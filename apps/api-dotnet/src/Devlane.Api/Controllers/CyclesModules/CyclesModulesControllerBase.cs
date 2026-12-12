using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.CyclesModules;
using Devlane.Domain.CyclesModules;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.CyclesModules;

public abstract class CyclesModulesControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
    /// <summary>Chạy một action và chuyển ngoại lệ nghiệp vụ thành phản hồi HTTP.</summary>
    protected static async Task<IResult> Run(HttpContext c, Func<Task<IResult>> f, string fail)
    {
        try
        {
            return await f();
        }
        catch (BadBody b)
        {
            return b.Detail is null ? Err(400, b.Message) : Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400);
        }
        catch (CmException e)
        {
            return e.Code switch
            {
                CmError.NotFound => Err(404, "Not found"),
                CmError.InvalidDates => Err(400, c.Items.TryGetValue("cm.datemsg", out var m) ? (string)m! : "start date must be on or before the end date"),
                CmError.InvalidTarget => Err(400, "Invalid target cycle"),
                _ => Err(500, fail),
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("CyclesModules").LogError(ex, "{Fail}", fail);
            return Err(500, fail);
        }
    }
    // ---- request helpers ----
    protected static readonly string[] Rfc3339 = ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];
    /// <summary>Phân tích chuỗi thời gian thành UTC, null nếu không hợp lệ.</summary>
    protected static DateTime? ParseTime(string? s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return null;
        }
        if (DateTimeOffset.TryParseExact(s, Rfc3339, CultureInfo.InvariantCulture, DateTimeStyles.None, out var o))
        {
            return o.UtcDateTime;
        }
        if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d))
        {
            return d;
        }
        return null;
    }
    /// <summary>Phân tích chuỗi ngày yyyy-MM-dd, null nếu không hợp lệ.</summary>
    protected static DateTime? ParseDateOnly(string? s) =>
        !string.IsNullOrEmpty(s) && DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : null;
    /// <summary>Port of parseUpdatableDate. absent -> unset; null/"" -> clear; unparsable -> 400.</summary>
    protected static DateField UpdatableDate(Body b, string key, bool dateOnly)
    {
        if (!b.Root.TryGetProperty(key, out var v))
        {
            return default;
        }
        if (v.ValueKind == JsonValueKind.Null)
        {
            return new(true, null);
        }
        if (v.ValueKind != JsonValueKind.String)
        {
            throw new BadBody("Invalid " + key);
        }
        var s = v.GetString()!.Trim();
        if (s == "")
        {
            return new(true, null);
        }
        var t = ParseTime(s) ?? throw new BadBody("Invalid " + key);
        if (dateOnly)
        {
            t = DateTime.SpecifyKind(t.Date, DateTimeKind.Utc);
        }
        return new(true, t);
    }
    /// <summary>Required body; Go's ShouldBindJSON error => 400 {error:"Invalid request", detail}.</summary>
    protected static async Task<Body> Required(HttpContext c)
    {
        var b = await Body.ReadAsync(c);
        return b ?? throw new BadBody("Invalid request", "invalid JSON");
    }
    /// <summary>Optional body (empty PATCH allowed); only a malformed non-empty body is an error.</summary>
    protected static async Task<Body> Optional(HttpContext c)
    {
        c.Request.EnableBuffering();
        using var sr = new StreamReader(c.Request.Body, leaveOpen: true);
        var text = await sr.ReadToEndAsync(c.RequestAborted);
        c.Request.Body.Position = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return new Body(JsonDocument.Parse("{}").RootElement);
        }
        return await Body.ReadAsync(c) ?? throw new BadBody("Invalid request", "invalid JSON");
    }
    /// <summary>Lấy trường name bắt buộc từ body.</summary>
    protected static string ReqName(Body b) =>
        b.Str("name") is { Length: > 0 } n ? n : throw new BadBody("Invalid request", "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag");
    /// <summary>Phân tích id dạng Guid, trả về lỗi 400 nếu sai.</summary>
    protected static bool Id(string s, string what, out Guid g, out IResult? err)
    {
        if (Guid.TryParse(s, out g))
        {
            err = null;
            return true;
        }
        err = Err(400, "Invalid " + what);
        return false;
    }
    /// <summary>Lấy một Guid tuỳ chọn từ body, ném lỗi nếu sai định dạng.</summary>
    protected static Guid? OptUuid(Body b, string key)
    {
        var s = b.Str(key);
        if (string.IsNullOrEmpty(s))
        {
            return null;
        }
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid " + key, "must be a valid UUID");
    }
    /// <summary>Lấy danh sách Guid từ body.</summary>
    protected static List<Guid> UuidList(Body b, string key)
    {
        var res = new List<Guid>();
        if (!b.Root.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null)
        {
            return res;
        }
        if (v.ValueKind != JsonValueKind.Array)
        {
            throw new BadBody("Invalid request", $"json: cannot unmarshal into field {key} of type []string");
        }
        foreach (var e in v.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.String)
            {
                throw new BadBody("Invalid request", $"json: cannot unmarshal into field {key} of type string");
            }
            var s = e.GetString();
            if (string.IsNullOrEmpty(s))
            {
                continue;
            }
            res.Add(Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid " + key, "must be valid UUIDs"));
        }
        return res;
    }
    /// <summary>Lấy trường issue_id bắt buộc từ body.</summary>
    protected static Guid IssueIdBody(Body b)
    {
        var s = b.Str("issue_id");
        if (string.IsNullOrEmpty(s))
        {
            throw new BadBody("Invalid request", "Key: 'IssueID' Error:Field validation for 'IssueID' failed on the 'required' tag");
        }
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", "invalid UUID");
    }
    /// <summary>Trả về JSON của dictionary với khoá Guid chuyển thành chuỗi.</summary>
    protected static IResult Json<T>(Dictionary<Guid, T> d) => Results.Json(d.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value));
}
