using Devlane.Application.Common.Interfaces;

namespace Devlane.Infrastructure.Storage;

public sealed class NullObjectStorage : IObjectStorage
{
    public bool Enabled => false;
    public string Bucket => "";
    public Task PutAsync(string o, Stream d, long s, string c, CancellationToken ct = default) => throw new InvalidOperationException("object storage is not configured");
    public Task<StoredObject?> GetAsync(string o, CancellationToken ct = default) => Task.FromResult<StoredObject?>(null);
    public Task DeleteAsync(string o, CancellationToken ct = default) => Task.CompletedTask;
    public string PresignedPutUrl(string o, string c, TimeSpan e) => throw new InvalidOperationException("object storage is not configured");
    public string PublicUrl(string o) => "";
}
