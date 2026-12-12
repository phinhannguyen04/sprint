using System.Text.Json;
using System.Text.Json.Nodes;

namespace Devlane.Domain.Common;

public static class IntegrationJson
{
    /// <summary>Đánh dấu thời gian là UTC.</summary>
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    /// <summary>Đánh dấu thời gian (có thể null) là UTC.</summary>
    public static DateTime? U(DateTime? d) => d is null ? null : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);
    /// <summary>Chỉ thêm khoá vào object khi chuỗi khác rỗng.</summary>
    public static void Put(Dictionary<string, object?> d, string k, string? v)
    {
        if (!string.IsNullOrEmpty(v))
        {
            d[k] = v;
        }

    }
    /// <summary>Chỉ thêm khoá vào object khi giá trị khác null.</summary>
    public static void Put(Dictionary<string, object?> d, string k, Guid? v)
    {
        if (v is not null)
        {
            d[k] = v;
        }

    }

    /// <summary>Parses a JSON object column. Null/blank/non-object yields null.</summary>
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
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Go omitempty on a map: drop when nil or empty.</summary>
    public static void PutObj(Dictionary<string, object?> d, string k, JsonObject? o)
    {
        if (o is { Count: > 0 })
        {
            d[k] = o;
        }

    }
}
