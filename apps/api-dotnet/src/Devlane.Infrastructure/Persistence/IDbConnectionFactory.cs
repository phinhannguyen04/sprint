using System.Data;

namespace Devlane.Infrastructure.Persistence;

public interface IDbConnectionFactory
{
    /// <summary>Mở một kết nối Oracle mới.</summary>
    Task<IDbConnection> OpenAsync(CancellationToken ct = default);
}
