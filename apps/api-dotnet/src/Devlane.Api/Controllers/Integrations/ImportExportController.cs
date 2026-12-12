using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Webhooks;
using Devlane.Domain.Integrations;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Integrations;

[ApiController]
[Authorize]
public sealed class ImportExportController(
    ImporterService importerService,
    ExportService exportService
) : IntegrationsControllerBase
{
    /// <summary>API: liệt kê các lượt nhập dữ liệu.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/importers/")]
    public Task<IResult> ListImporters([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project ID"));
        }
        return ImportRun(async () => Results.Ok((await importerService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(i => i.ToJson()).ToList()), HttpContext);
    }

    /// <summary>API: lấy một lượt nhập dữ liệu.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/importers/{importerId}/")]
    public Task<IResult> GetImporter(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string importerId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project ID"));
        }
        if (!Guid.TryParse(importerId, out var id))
        {
            return Task.FromResult(Err(400, "Invalid import ID"));
        }
        return ImportRun(async () => Results.Ok((await importerService.GetAsync(slug, pid, HttpContext.Me().Id, id, HttpContext.RequestAborted)).ToJson()), HttpContext);
    }

    /// <summary>API: nhập issue từ file CSV tải lên.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/importers/")]
    public async Task<IResult> ImportCsv([FromRoute] string slug, [FromRoute] string projectId)
    {
        const long maxUpload = 10 << 20;
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        Microsoft.AspNetCore.Http.IFormFile? file = null;
        try
        {
            if (Request.HasFormContentType)
            {
                file = (await Request.ReadFormAsync(HttpContext.RequestAborted)).Files.GetFile("file");
            }
        }
        catch (Exception e) when (e is InvalidDataException or BadHttpRequestException or IOException)
        {
            file = null;
        }
        if (file is null)
        {
            return Err(400, "A CSV file is required (field 'file')");
        }
        if (file.Length > maxUpload)
        {
            return Err(413, "The CSV file is too large");
        }
        string text;
        try
        {
            using var rd = new StreamReader(file.OpenReadStream(), new System.Text.UTF8Encoding(false));
            text = await rd.ReadToEndAsync(HttpContext.RequestAborted);
        }
        catch (IOException)
        {
            return Err(400, "Could not read the uploaded file");
        }
        return await ImportRun(async () =>
            Results.Json((await importerService.CreateCsvAsync(slug, pid, HttpContext.Me().Id, file.FileName, text, HttpContext.RequestAborted)).ToJson(), statusCode: 201), HttpContext);
    }

    /// <summary>API: xuất issue của các project được chọn.</summary>
    [HttpPost("api/workspaces/{slug}/exports/")]
    public async Task<IResult> CreateExport([FromRoute] string slug)
    {
        var b = await ReadObject(HttpContext);
        if (b is null)
        {
            return Bad("invalid JSON body");
        }
        var ids = new List<Guid>();
        string? name = null;
        try
        {
            if (b["name"] is { } nn)
            {
                name = nn.GetValue<string>();
            }
            if (b["project_ids"] is JsonArray arr)
            {
                foreach (var el in arr)
                {
                    var sv = el?.GetValue<string>() ?? "";
                    if (!Guid.TryParse(sv, out var g))
                    {
                        return Err(400, "Invalid project ID: " + sv);
                    }
                    ids.Add(g);
                }
            }
            else if (b["project_ids"] is not null)
            {
                return Bad("json: cannot unmarshal into Go struct field .project_ids of type []string");
            }
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException)
        {
            return Bad("json: cannot unmarshal into Go struct field");
        }
        try
        {
            var (file, data) = await exportService.ExportIssuesAsync(slug, HttpContext.Me().Id, ids, name, HttpContext.RequestAborted);
            Response.Headers.ContentDisposition = $"attachment; filename=\"{file}\"";
            return Results.Bytes(data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        }
        catch (ExportException e)
        {
            return e.Code switch
            {
                ExpError.Workspace or ExpError.ProjectNotFound => Err(404, "Not found"),
                ExpError.Forbidden => Err(403, "Not a member of this workspace"),
                _ => Err(400, "Select at least one project to export"),
            };
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Export").LogError(e, "export failed");
            return Err(500, "Failed to generate export");
        }
    }

    /// <summary>API: liệt kê lịch sử xuất dữ liệu.</summary>
    [HttpGet("api/workspaces/{slug}/exports/")]
    public async Task<IResult> ListExports([FromRoute] string slug)
    {
        try
        {
            return Results.Ok(new { exports = (await exportService.ListHistoryAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson()).ToList() });
        }
        catch (ExportException e)
        {
            return e.Code == ExpError.Workspace ? Err(404, "Workspace not found") : Err(403, "Not a member of this workspace");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Export").LogError(e, "list exports failed");
            return Err(500, "Failed to list exports");
        }
    }
}
