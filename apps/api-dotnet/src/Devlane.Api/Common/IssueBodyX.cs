using System.Text.Json;
using Devlane.Api.Common;

namespace Devlane.Api.Common;

public static class IssueBodyX
{
    /// <summary>Tạo lỗi request không hợp lệ kèm chi tiết.</summary>
    private static BadBody Bad(string detail) => new("Invalid request", detail);

    /// <summary>Đọc trường dạng UUID, ném lỗi nếu sai định dạng.</summary>
    public static Guid? Uuid(this Body b, string k)
    {
        var s = b.Str(k);
        if (s is null)
        {
            return null;
        }
        return Guid.TryParse(s, out var g) ? g : throw Bad($"invalid UUID format: {s}");
    }

    /// <summary>Array of uuid strings; null when absent/null.</summary>
    public static List<Guid>? UuidList(this Body b, string k)
    {
        if (!b.Root.TryGetProperty(k, out var v) || v.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        if (v.ValueKind != JsonValueKind.Array)
        {
            throw Bad($"json: cannot unmarshal into field {k} of type []uuid.UUID");
        }
        var res = new List<Guid>();
        foreach (var e in v.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.String || !Guid.TryParse(e.GetString(), out var g))
            {
                throw Bad($"invalid UUID in field {k}");
            }
            res.Add(g);
        }
        return res;
    }

    /// <summary>Tạo thông điệp lỗi thiếu trường bắt buộc.</summary>
    public static string RequiredDetail(string field) => $"Key: '{field}' Error:Field validation for '{field}' failed on the 'required' tag";

    /// <summary>Port of handler.parseUpdatableDate. ok=false -> 400.</summary>
    public static (bool Set, DateTime? Value, bool Ok) UpdatableDate(this Body b, string k)
    {
        if (!b.Root.TryGetProperty(k, out var v))
        {
            return (false, null, true);
        }
        if (v.ValueKind == JsonValueKind.Null)
        {
            return (true, null, true);
        }
        if (v.ValueKind != JsonValueKind.String)
        {
            return (false, null, false);
        }
        var s = v.GetString()!.Trim();
        if (s == "")
        {
            return (true, null, true);
        }
        if (DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dto) && s.Contains('T'))
        {
            return (true, dto.DateTime.Date, true);
        }
        if (DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
        {
            return (true, d, true);
        }
        return (false, null, false);
    }
}
