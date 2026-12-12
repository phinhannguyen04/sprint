namespace Devlane.Domain.Common;

public static class ProjectJson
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
}
