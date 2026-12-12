using System.Text.Json.Nodes;

namespace Devlane.Domain.Common;

public static class ViewJson
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static DateTime? U(DateTime? d) => d is null ? null : U(d.Value);

    /// <summary>Parses stored JSON text into an object; null when absent/invalid/not an object.</summary>
    public static JsonObject? Obj(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        try { return JsonNode.Parse(s) as JsonObject; } catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Go's `omitempty` on a map: emit only when non-empty.</summary>
    public static void PutMap(Dictionary<string, object?> d, string key, string? json)
    {
        var o = Obj(json);
        if (o is { Count: > 0 }) d[key] = o;
    }

    public static void Put(Dictionary<string, object?> d, string key, string? v) { if (!string.IsNullOrEmpty(v)) d[key] = v; }
    public static void Put(Dictionary<string, object?> d, string key, Guid? v) { if (v is not null) d[key] = v; }
}
