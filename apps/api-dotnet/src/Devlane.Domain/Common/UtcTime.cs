namespace Devlane.Domain.Common;

public static class UtcTime
{
    public static DateTime? Of(DateTime? v) => v is null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc);
    public static DateTime Of(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc);
}
