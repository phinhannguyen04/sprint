namespace Devlane.Domain.Common;

public static class EpicJson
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
    /// <summary>Chỉ thêm thời gian vào object khi có giá trị, theo UTC.</summary>
    public static void Put(Dictionary<string, object?> d, string k, DateTime? v)
    {
        if (v is not null)
        {
            d[k] = U(v.Value);
        }

    }
    /// <summary>Chuyển Guid thành chuỗi.</summary>
    public static string S(Guid g) => g.ToString();
    /// <summary>Chuyển Guid (có thể null) thành chuỗi.</summary>
    public static string? S(Guid? g) => g?.ToString();
}
