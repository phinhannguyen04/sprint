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

public abstract class CyclesModulesControllerBase : ApiControllerBase
{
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
    /// <summary>Ngày có thể sửa hoặc xoá: không gửi thì giữ nguyên, null hoặc "" thì xoá, sai định dạng trả 400.</summary>
    protected static DateField UpdatableDate(JsonElement v, string key, bool dateOnly)
    {
        if (v.ValueKind == JsonValueKind.Undefined)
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
    /// <summary>Lấy trường name bắt buộc từ body.</summary>
    protected static string ReqName(string? name) =>
        name is { Length: > 0 } n ? n : throw new BadBody("Invalid request", "name is required");
    /// <summary>Lấy một Guid tuỳ chọn từ body, ném lỗi nếu sai định dạng.</summary>
    protected static Guid? OptUuid(string? s, string key)
    {
        if (string.IsNullOrEmpty(s))
        {
            return null;
        }
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid " + key, "must be a valid UUID");
    }
    /// <summary>Lấy danh sách Guid từ body.</summary>
    protected static List<Guid> UuidList(List<string?>? values, string key)
    {
        var res = new List<Guid>();
        foreach (var s in values ?? [])
        {
            if (s is null)
            {
                throw new BadBody("Invalid request", $"{key} must contain only strings");
            }
            if (string.IsNullOrEmpty(s))
            {
                continue;
            }
            res.Add(Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid " + key, "must be valid UUIDs"));
        }
        return res;
    }
    /// <summary>Lấy trường issue_id bắt buộc từ body.</summary>
    protected static Guid IssueIdBody(string? s)
    {
        if (string.IsNullOrEmpty(s))
        {
            throw new BadBody("Invalid request", "issue_id is required");
        }
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", "invalid UUID");
    }
    /// <summary>Trả về JSON của dictionary với khoá Guid chuyển thành chuỗi.</summary>
    protected static IResult Json<T>(Dictionary<Guid, T> d) => Results.Json(d.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value));
}
