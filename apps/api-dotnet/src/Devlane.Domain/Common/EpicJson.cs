namespace Devlane.Domain.Common;

public static class EpicJson
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static DateTime? U(DateTime? d) => d is null ? null : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);
    public static void Put(Dictionary<string, object?> d, string k, string? v) { if (!string.IsNullOrEmpty(v)) d[k] = v; }
    public static void Put(Dictionary<string, object?> d, string k, Guid? v) { if (v is not null) d[k] = v; }
    public static void Put(Dictionary<string, object?> d, string k, DateTime? v) { if (v is not null) d[k] = U(v.Value); }
    public static string S(Guid g) => g.ToString();
    public static string? S(Guid? g) => g?.ToString();
}
