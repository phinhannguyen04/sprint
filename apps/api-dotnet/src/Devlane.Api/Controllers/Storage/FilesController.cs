using Devlane.Api.Common;
using Devlane.Application.Common.Interfaces;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.Storage;

[ApiController]
[Authorize]
public sealed class FilesController(
    IObjectStorage objectStorage
) : ControllerBase
{
    private const long MaxUploadSize = 5 << 20;
    /// <summary>Nhận diện loại ảnh từ các byte đầu của file.</summary>
    private static string? DetectImageType(byte[] b, int n)
    {
        if (n >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
        {
            return "image/jpeg";
        }
        if (n >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A)
        {
            return "image/png";
        }
        if (n >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P')
        {
            return "image/webp";
        }
        return null;
    }
    /// <summary>Kiểm tra đường dẫn đối tượng có được phép phục vụ hay không.</summary>
    public static bool IsServableObjectPath(string path) =>
        path != "" && !path.Contains("..") && (path.StartsWith("uploads/") || path.StartsWith("attachments/"));
    /// <summary>"attachments/&lt;issueId&gt;/&lt;assetId&gt;" -> ids.</summary>
    public static bool TryParseAttachmentPath(string path, out Guid issueId, out Guid assetId)
    {
        issueId = assetId = Guid.Empty;
        var parts = path.Split('/');
        return parts.Length == 3 && parts[0] == "attachments" && Guid.TryParse(parts[1], out issueId) && Guid.TryParse(parts[2], out assetId);
    }

    /// <summary>API: tải ảnh lên kho lưu trữ.</summary>
    [HttpPost("api/upload")]
    public async Task<IResult> Upload(CancellationToken ct)
    {
        if (!objectStorage.Enabled)
        {
            return ApiResults.Err(503, "File upload is not configured");
        }
        IFormFile? file;
        try
        {
            file = Request.HasFormContentType ? (await Request.ReadFormAsync(ct)).Files.GetFile("file") : null;
        }
        catch (Exception ex)
        {
            return Results.Json(new { error = "No file provided", detail = ex.Message }, statusCode: 400);
        }
        if (file is null)
        {
            return Results.Json(new { error = "No file provided", detail = "http: no such file" }, statusCode: 400);
        }
        if (file.Length > MaxUploadSize)
        {
            return ApiResults.Err(400, "File too large. Maximum size is 5MB.");
        }

        await using var f = file.OpenReadStream();
        var head = new byte[512];
        var n = 0;
        int r;
        while (n < head.Length && (r = await f.ReadAsync(head.AsMemory(n), ct)) > 0)
        {
            n += r;
        }
        var contentType = DetectImageType(head, n); // magic bytes, never the client Content-Type
        if (contentType is null)
        {
            return ApiResults.Err(400, "Invalid file type. Supported: .jpeg, .jpg, .png, .webp");
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpeg" or ".jpg" or ".png" or ".webp"))
        {
            ext = ".jpg";
        }
        var now = DateTime.UtcNow;
        var objectName = $"uploads/{now.Year}/{now.Month:D2}/{Guid.NewGuid()}{ext}";

        using var body = new MemoryStream();
        await body.WriteAsync(head.AsMemory(0, n), ct);
        await f.CopyToAsync(body, ct);
        body.Position = 0;
        try
        {
            await objectStorage.PutAsync(objectName, body, file.Length, contentType, ct);
        }
        catch
        {
            return ApiResults.Err(500, "Failed to upload file");
        }
        return Results.Json(new { url = "/api/files/" + objectName });
    }

    /// <summary>API: trả file từ kho lưu trữ, kiểm tra quyền với file đính kèm.</summary>
    [HttpGet("api/files/{**path}")]
    public async Task<IResult> GetFile([FromRoute] string path, CancellationToken ct)
    {
        if (!objectStorage.Enabled)
        {
            return Results.StatusCode(503);
        }
        path = path.TrimStart('/');
        if (!IsServableObjectPath(path))
        {
            return Results.StatusCode(400);
        }

        if (path.StartsWith("attachments/"))
        {
            var auth = HttpContext.RequestServices.GetService<IAttachmentDownloadAuthorizer>();
            if (auth is null)
            {
                return Results.StatusCode(503);
            }
            if (!TryParseAttachmentPath(path, out var issueId, out var assetId))
            {
                return Results.StatusCode(400);
            }
            if (!await auth.AuthorizeDownloadAsync(issueId, assetId, ApiResults.Me(HttpContext).Id, ct))
            {
                return Results.StatusCode(404);
            }
        }

        var obj = await objectStorage.GetAsync(path, ct);
        if (obj is null)
        {
            return Results.StatusCode(404);
        }
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Attachments are arbitrary user files: force download so uploaded HTML/SVG can't run on the API origin.
        Response.Headers["Content-Disposition"] = path.StartsWith("attachments/") ? "attachment" : "inline";
        Response.RegisterForDispose(obj);
        return Results.Stream(obj.Content, obj.ContentType);
    }
}
