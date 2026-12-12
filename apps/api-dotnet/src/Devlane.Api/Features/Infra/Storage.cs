using Amazon.S3;
using Amazon.S3.Model;
using Devlane.Api.Config;
using ApiH = Devlane.Api.Http.Api;
using Devlane.Api.Http;
using System.Text.RegularExpressions;

namespace Devlane.Api.Features.Infra;

public sealed record StoredObject(Stream Content, string ContentType, long Length) : IDisposable
{
    public void Dispose() => Content.Dispose();
}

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

public sealed class S3ObjectStorage : IObjectStorage, IDisposable
{
    private readonly AmazonS3Client _s3;
    private readonly string _scheme, _endpoint;
    public string Bucket { get; }
    public bool Enabled => true;
    private S3ObjectStorage(AmazonS3Client s3, string bucket, string endpoint, bool ssl) { _s3 = s3; Bucket = bucket; _endpoint = endpoint; _scheme = ssl ? "https" : "http"; }
    public void Dispose() => _s3.Dispose();

    public static S3ObjectStorage? TryConnect(AppConfig cfg, ILogger log)
    {
        try
        {
            var scheme = cfg.MinioUseSsl ? "https" : "http";
            var s3 = new AmazonS3Client(
                new Amazon.Runtime.BasicAWSCredentials(cfg.MinioAccessKeyId, cfg.MinioSecretAccessKey),
                new AmazonS3Config
                {
                    ServiceURL = $"{scheme}://{cfg.MinioEndpoint}",
                    ForcePathStyle = true,
                    AuthenticationRegion = "us-east-1",
                    Timeout = TimeSpan.FromSeconds(30),
                    MaxErrorRetry = 0,
                });
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var exists = Amazon.S3.Util.AmazonS3Util.DoesS3BucketExistV2Async(s3, cfg.MinioBucket).WaitAsync(cts.Token).GetAwaiter().GetResult();
            if (!exists)
            {
                s3.PutBucketAsync(cfg.MinioBucket, cts.Token).GetAwaiter().GetResult();
                log.LogInformation("minio bucket created bucket={Bucket}", cfg.MinioBucket);
            }
            log.LogInformation("minio connected endpoint={Endpoint} bucket={Bucket}", cfg.MinioEndpoint, cfg.MinioBucket);
            return new S3ObjectStorage(s3, cfg.MinioBucket, cfg.MinioEndpoint, cfg.MinioUseSsl);
        }
        catch (Exception ex)
        {
            log.LogWarning("minio unavailable, uploads disabled: {Error}", ex.Message);
            return null;
        }
    }

    public async Task PutAsync(string objectName, Stream data, long size, string contentType, CancellationToken ct = default)
    {
        // Buffer: S3 SDK needs a seekable stream with known length for signing.
        using var ms = new MemoryStream();
        await data.CopyToAsync(ms, ct);
        ms.Position = 0;
        await _s3.PutObjectAsync(new PutObjectRequest { BucketName = Bucket, Key = objectName, InputStream = ms, ContentType = contentType, AutoCloseStream = false, UseChunkEncoding = false }, ct);
    }

    public async Task<StoredObject?> GetAsync(string objectName, CancellationToken ct = default)
    {
        try
        {
            var r = await _s3.GetObjectAsync(Bucket, objectName, ct);
            return new StoredObject(r.ResponseStream, r.Headers.ContentType ?? "application/octet-stream", r.ContentLength);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }

    public Task DeleteAsync(string objectName, CancellationToken ct = default) => _s3.DeleteObjectAsync(Bucket, objectName, ct);

    public string PresignedPutUrl(string objectName, string contentType, TimeSpan expiry) =>
        _s3.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = Bucket, Key = objectName, Verb = HttpVerb.PUT, ContentType = contentType,
            Expires = DateTime.UtcNow.Add(expiry), Protocol = _scheme == "https" ? Protocol.HTTPS : Protocol.HTTP,
        });

    public string PublicUrl(string objectName) => $"{_scheme}://{_endpoint}/{Bucket}/{objectName}";
}

/// <summary>
/// Optional: the Attachments feature registers one of these so GET /api/files/attachments/... can authorize the caller
/// (Go AttachmentService.AuthorizeDownload). Return false for "not found or forbidden" (-> 404). If none is registered,
/// attachment paths answer 503 exactly like Go with a nil service.
/// </summary>
public interface IAttachmentDownloadAuthorizer
{
    Task<bool> AuthorizeDownloadAsync(Guid issueId, Guid assetId, Guid userId, CancellationToken ct);
}

public static class UploadEndpoints
{
    private const long MaxUploadSize = 5 << 20;

    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/upload", Upload);
        api.MapGet("/files/{**path}", ServeFile);
    }

    private static string? DetectImageType(byte[] b, int n)
    {
        if (n >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (n >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A) return "image/png";
        if (n >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
        return null;
    }

    private static async Task<IResult> Upload(HttpContext ctx, IObjectStorage storage, CancellationToken ct)
    {
        if (!storage.Enabled) return ApiH.Err(503, "File upload is not configured");
        IFormFile? file;
        try { file = ctx.Request.HasFormContentType ? (await ctx.Request.ReadFormAsync(ct)).Files.GetFile("file") : null; }
        catch (Exception ex) { return Results.Json(new { error = "No file provided", detail = ex.Message }, statusCode: 400); }
        if (file is null) return Results.Json(new { error = "No file provided", detail = "http: no such file" }, statusCode: 400);
        if (file.Length > MaxUploadSize) return ApiH.Err(400, "File too large. Maximum size is 5MB.");

        await using var f = file.OpenReadStream();
        var head = new byte[512];
        var n = 0; int r;
        while (n < head.Length && (r = await f.ReadAsync(head.AsMemory(n), ct)) > 0) n += r;
        var contentType = DetectImageType(head, n); // magic bytes, never the client Content-Type
        if (contentType is null) return ApiH.Err(400, "Invalid file type. Supported: .jpeg, .jpg, .png, .webp");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpeg" or ".jpg" or ".png" or ".webp")) ext = ".jpg";
        var now = DateTime.UtcNow;
        var objectName = $"uploads/{now.Year}/{now.Month:D2}/{Guid.NewGuid()}{ext}";

        using var body = new MemoryStream();
        await body.WriteAsync(head.AsMemory(0, n), ct);
        await f.CopyToAsync(body, ct);
        body.Position = 0;
        try { await storage.PutAsync(objectName, body, file.Length, contentType, ct); }
        catch { return ApiH.Err(500, "Failed to upload file"); }
        return Results.Json(new { url = "/api/files/" + objectName });
    }

    public static bool IsServableObjectPath(string path) =>
        path != "" && !path.Contains("..") && (path.StartsWith("uploads/") || path.StartsWith("attachments/"));

    /// <summary>"attachments/&lt;issueId&gt;/&lt;assetId&gt;" -> ids.</summary>
    public static bool TryParseAttachmentPath(string path, out Guid issueId, out Guid assetId)
    {
        issueId = assetId = Guid.Empty;
        var parts = path.Split('/');
        return parts.Length == 3 && parts[0] == "attachments" && Guid.TryParse(parts[1], out issueId) && Guid.TryParse(parts[2], out assetId);
    }

    private static async Task<IResult> ServeFile(HttpContext ctx, string path, IObjectStorage storage, CancellationToken ct)
    {
        if (!storage.Enabled) return Results.StatusCode(503);
        path = path.TrimStart('/');
        if (!IsServableObjectPath(path)) return Results.StatusCode(400);

        if (path.StartsWith("attachments/"))
        {
            var auth = ctx.RequestServices.GetService<IAttachmentDownloadAuthorizer>();
            if (auth is null) return Results.StatusCode(503);
            if (!TryParseAttachmentPath(path, out var issueId, out var assetId)) return Results.StatusCode(400);
            if (!await auth.AuthorizeDownloadAsync(issueId, assetId, Devlane.Api.Http.Api.Me(ctx).Id, ct)) return Results.StatusCode(404);
        }

        var obj = await storage.GetAsync(path, ct);
        if (obj is null) return Results.StatusCode(404);
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Attachments are arbitrary user files: force download so uploaded HTML/SVG can't run on the API origin.
        ctx.Response.Headers["Content-Disposition"] = path.StartsWith("attachments/") ? "attachment" : "inline";
        ctx.Response.RegisterForDispose(obj);
        return Results.Stream(obj.Content, obj.ContentType);
    }
}
