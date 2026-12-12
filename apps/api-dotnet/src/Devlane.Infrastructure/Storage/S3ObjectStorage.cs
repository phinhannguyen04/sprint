using Amazon.S3;
using Amazon.S3.Model;
using Devlane.Application.Common;
using Devlane.Application.Common.Interfaces;

namespace Devlane.Infrastructure.Storage;

public sealed class S3ObjectStorage : IObjectStorage, IDisposable
{
    private readonly AmazonS3Client _s3;
    private readonly string _scheme, _endpoint;
    public string Bucket { get; }
    public bool Enabled => true;
    /// <summary>Khởi tạo kho lưu trữ với client S3, bucket và endpoint.</summary>
    private S3ObjectStorage(AmazonS3Client s3, string bucket, string endpoint, bool ssl)
    {
        _s3 = s3;
        Bucket = bucket;
        _endpoint = endpoint;
        _scheme = ssl ? "https" : "http";
    }
    /// <summary>Giải phóng client S3.</summary>
    public void Dispose() => _s3.Dispose();

    /// <summary>Thử kết nối MinIO/S3, trả về null nếu thất bại.</summary>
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

    /// <inheritdoc />
    public async Task PutAsync(string objectName, Stream data, long size, string contentType, CancellationToken ct = default)
    {
        // Buffer: S3 SDK needs a seekable stream with known length for signing.
        using var ms = new MemoryStream();
        await data.CopyToAsync(ms, ct);
        ms.Position = 0;
        await _s3.PutObjectAsync(new PutObjectRequest { BucketName = Bucket, Key = objectName, InputStream = ms, ContentType = contentType, AutoCloseStream = false, UseChunkEncoding = false }, ct);
    }

    /// <inheritdoc />
    public async Task<StoredObject?> GetAsync(string objectName, CancellationToken ct = default)
    {
        try
        {
            var r = await _s3.GetObjectAsync(Bucket, objectName, ct);
            return new StoredObject(r.ResponseStream, r.Headers.ContentType ?? "application/octet-stream", r.ContentLength);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public Task DeleteAsync(string objectName, CancellationToken ct = default) => _s3.DeleteObjectAsync(Bucket, objectName, ct);

    /// <inheritdoc />
    public string PresignedPutUrl(string objectName, string contentType, TimeSpan expiry) =>
        _s3.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = Bucket,
            Key = objectName,
            Verb = HttpVerb.PUT,
            ContentType = contentType,
            Expires = DateTime.UtcNow.Add(expiry),
            Protocol = _scheme == "https" ? Protocol.HTTPS : Protocol.HTTP,
        });

    /// <inheritdoc />
    public string PublicUrl(string objectName) => $"{_scheme}://{_endpoint}/{Bucket}/{objectName}";
}
