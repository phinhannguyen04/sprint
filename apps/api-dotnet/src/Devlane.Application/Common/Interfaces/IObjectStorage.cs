namespace Devlane.Application.Common.Interfaces;

/// <summary>Object storage (MinIO / S3). When unreachable the registered instance is <see cref="NullObjectStorage"/> (Enabled=false).</summary>
public interface IObjectStorage
{
    bool Enabled { get; }
    string Bucket { get; }
    Task PutAsync(string objectName, Stream data, long size, string contentType, CancellationToken ct = default);
    /// <summary>Null when the object does not exist.</summary>
    Task<StoredObject?> GetAsync(string objectName, CancellationToken ct = default);
    Task DeleteAsync(string objectName, CancellationToken ct = default);
    /// <summary>Browser-direct upload: presigned PUT URL (Go uses a POST policy; S3 SDK presigns PUT).</summary>
    string PresignedPutUrl(string objectName, string contentType, TimeSpan expiry);
    string PublicUrl(string objectName);
}
