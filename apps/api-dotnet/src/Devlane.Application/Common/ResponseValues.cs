using System.Text.Json;
using System.Text.Json.Nodes;

namespace Devlane.Application.Common;

/// <summary>Các quy tắc chung khi đưa giá trị của entity vào dữ liệu trả về.</summary>
public static class ResponseValues
{
    /// <summary>Đánh dấu thời điểm đọc từ cơ sở dữ liệu là UTC.</summary>
    public static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    /// <summary>Đánh dấu thời điểm đọc từ cơ sở dữ liệu là UTC, giữ nguyên null.</summary>
    public static DateTime? Utc(DateTime? value) => value is null ? null : Utc(value.Value);

    /// <summary>Chuỗi rỗng được coi như không có.</summary>
    public static string? Text(string? value) => string.IsNullOrEmpty(value) ? null : value;

    /// <summary>Đọc JSON bất kỳ, null nếu trống hoặc hỏng.</summary>
    public static JsonNode? Json(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Đọc JSON object, null nếu trống, hỏng hoặc không phải object.</summary>
    public static JsonObject? Object(string? text) => Json(text) as JsonObject;

    /// <summary>Như <see cref="Object"/> nhưng object rỗng cũng là null; <paramref name="without"/> là khoá bí mật cần bỏ.</summary>
    public static JsonObject? FilledObject(string? text, string? without = null)
    {
        var o = Object(text);
        if (without is not null)
        {
            o?.Remove(without);
        }
        return o is { Count: > 0 } ? o : null;
    }
}
