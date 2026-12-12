namespace Devlane.Domain.Common;

public static class ExtrasJson
{
    /// <summary>Oracle returns Kind=Unspecified; tag as UTC so output matches Go (RFC3339 with Z).</summary>
    public static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    /// <summary>Đánh dấu thời gian (có thể null) là UTC.</summary>
    public static DateTime? Utc(DateTime? d) => d is null ? null : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);
}
