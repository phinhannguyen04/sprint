namespace Devlane.Application.Common.Interfaces;

public sealed record StoredObject(Stream Content, string ContentType, long Length) : IDisposable
{
    public void Dispose() => Content.Dispose();
}
