namespace Devlane.Domain.Common;

public static class IssueJson
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static void Put(Dictionary<string, object?> d, string key, string? v) { if (!string.IsNullOrEmpty(v)) d[key] = v; }
    public static void Put(Dictionary<string, object?> d, string key, Guid? v) { if (v is not null) d[key] = v; }
    public static void PutTime(Dictionary<string, object?> d, string key, DateTime? v) { if (v is not null) d[key] = U(v.Value); }
    public static string? S(Guid? g) => g?.ToString();
    public static string DateStr(DateTime? d) => d is null ? "" : d.Value.ToString("yyyy-MM-dd");
    public static string GuidStr(Guid? g) => g is null || g == Guid.Empty ? "" : g.Value.ToString();
}
