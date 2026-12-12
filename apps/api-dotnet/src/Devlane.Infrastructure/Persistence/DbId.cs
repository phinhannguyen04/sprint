namespace Devlane.Infrastructure.Persistence;

/// <summary>Id được lưu dạng VARCHAR2(36) và phải bind bằng chuỗi vì ODP.NET không bind được <see cref="Guid"/>.</summary>
public static class DbId
{
    /// <summary>Chuỗi để bind cho một id.</summary>
    public static string Of(Guid id) => id.ToString();

    /// <summary>Chuỗi để bind cho một id có thể null.</summary>
    public static string? Of(Guid? id) => id?.ToString();
}
