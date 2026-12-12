using System.Text.Json.Nodes;

namespace Devlane.Domain.Common;

public static class ViewJson
{
    /// <summary>Đánh dấu thời gian là UTC.</summary>
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    /// <summary>Đánh dấu thời gian (có thể null) là UTC.</summary>
    public static DateTime? U(DateTime? d) => d is null ? null : U(d.Value);

    /// <summary>Parses stored JSON text into an object; null when absent/invalid/not an object.</summary>
    public static JsonObject? Obj(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return null;
        }
        try
        {
            return JsonNode.Parse(s) as JsonObject;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Go's `omitempty` on a map: emit only when non-empty.</summary>
    public static void PutMap(Dictionary<string, object?> d, string key, string? json)
    {
        var o = Obj(json);
        if (o is { Count: > 0 })
        {
            d[key] = o;
        }
    }

    /// <summary>Chỉ thêm khoá vào object khi chuỗi khác rỗng.</summary>
    public static void Put(Dictionary<string, object?> d, string key, string? v)
    {
        if (!string.IsNullOrEmpty(v))
        {
            d[key] = v;
        }

    }
    /// <summary>Chỉ thêm khoá vào object khi giá trị khác null.</summary>
    public static void Put(Dictionary<string, object?> d, string key, Guid? v)
    {
        if (v is not null)
        {
            d[key] = v;
        }

    }
}
