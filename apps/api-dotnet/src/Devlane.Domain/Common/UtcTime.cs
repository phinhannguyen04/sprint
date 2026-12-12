namespace Devlane.Domain.Common;

public static class UtcTime
{
    /// <summary>Đánh dấu thời gian (có thể null) là UTC.</summary>
    public static DateTime? Of(DateTime? v) => v is null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc);
    /// <summary>Đánh dấu thời gian là UTC.</summary>
    public static DateTime Of(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc);
}
