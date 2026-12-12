using System.Globalization;
using System.Text.Json;

namespace Devlane.Api.Common;

public static class IssueRequestRules
{
    /// <summary>Tạo thông điệp lỗi thiếu trường bắt buộc.</summary>
    public static string RequiredDetail(string field) => $"{field} is required";

    /// <summary>Ngày có thể sửa hoặc xoá: không gửi, gửi null/"" để xoá, hoặc một ngày. Ok=false nghĩa là sai định dạng.</summary>
    public static (bool Set, DateTime? Value, bool Ok) UpdatableDate(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Undefined)
        {
            return (false, null, true);
        }
        if (value.ValueKind == JsonValueKind.Null)
        {
            return (true, null, true);
        }
        if (value.ValueKind != JsonValueKind.String)
        {
            return (false, null, false);
        }
        var s = value.GetString()!.Trim();
        if (s == "")
        {
            return (true, null, true);
        }
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto) && s.Contains('T'))
        {
            return (true, dto.DateTime.Date, true);
        }
        if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            return (true, d, true);
        }
        return (false, null, false);
    }
}
