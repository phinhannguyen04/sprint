namespace Devlane.Application.Common.Interfaces;

public interface IDatabaseHealth
{
    /// <summary>Kiểm tra kết nối database bằng một truy vấn đơn giản.</summary>
    Task PingAsync(CancellationToken ct);
}
