namespace Devlane.Application.Common.Interfaces;

public sealed record StoredObject(Stream Content, string ContentType, long Length) : IDisposable
{
    /// <summary>Giải phóng luồng nội dung của file.</summary>
    public void Dispose() => Content.Dispose();
}
