namespace Devlane.Domain.Common;

public static class IssueJson
{
    /// <summary>Đánh dấu thời gian là UTC.</summary>
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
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
    /// <summary>Chỉ thêm thời gian vào object khi có giá trị, theo UTC.</summary>
    public static void PutTime(Dictionary<string, object?> d, string key, DateTime? v)
    {
        if (v is not null)
        {
            d[key] = U(v.Value);
        }

    }
    /// <summary>Chuyển Guid (có thể null) thành chuỗi.</summary>
    public static string? S(Guid? g) => g?.ToString();
    /// <summary>Định dạng ngày theo yyyy-MM-dd, rỗng nếu không có.</summary>
    public static string DateStr(DateTime? d) => d is null ? "" : d.Value.ToString("yyyy-MM-dd");
    /// <summary>Chuyển Guid thành chuỗi, rỗng nếu null hoặc Guid.Empty.</summary>
    public static string GuidStr(Guid? g) => g is null || g == Guid.Empty ? "" : g.Value.ToString();
}
