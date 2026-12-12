using System.Text.Json.Nodes;
using Devlane.Application.Common;
using Devlane.Application.Messaging;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Integrations;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Integrations;

/// <summary>Import dữ liệu (hiện chỉ CSV).</summary>
public sealed class ImporterService(IImportExportStore store, WorkspaceService wss, IProjectStore projects, IStateStore states, ImportIssueWriter writer,
    IQueuePublisher queue, ILogger<ImporterService> log)
{
    private const int MaxRows = 5000;

    /// <summary>Kiểm tra quyền truy cập workspace và project trước khi nhập dữ liệu.</summary>
    private async Task<Workspace> EnsureAccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        Workspace w;
        try
        {
            (w, _) = await wss.GetWithRoleAsync(slug, userId, ct);
        }
        catch (ServiceException<WsError> e) when (e.Code == WsError.NotFound)
        {
            throw new ServiceException<ImpError>(ImpError.Workspace, "workspace not found");
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<ImpError>(ImpError.Forbidden, "you do not have access to this project");
        }
        if (!await projects.IsInWorkspaceAsync(projectId, w.Id, ct))
        {
            throw new ServiceException<ImpError>(ImpError.NotFound, "import not found");
        }
        return w;
    }

    /// <summary>Lấy ô theo chỉ số, rỗng nếu vượt phạm vi.</summary>
    private static string Field(List<string> rec, int idx) => idx < 0 || idx >= rec.Count ? "" : rec[idx];
    /// <summary>Tìm chỉ số cột đầu tiên khớp với một trong các tên.</summary>
    private static int First(Dictionary<string, int> col, params string[] names)
    {
        foreach (var n in names)
        {
            if (col.TryGetValue(n, out var i))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Phân tích file CSV thành các dòng issue cần nhập.</summary>
    public static List<ImportRecord> ParseCsv(string text)
    {
        List<List<string>> recs;
        try
        {
            recs = CsvReader.Parse(text);
        }
        catch (FormatException e)
        {
            throw new ServiceException<ImpError>(ImpError.BadFile, "could not parse the CSV file: " + e.Message);
        }
        if (recs.Count == 0)
        {
            throw new ServiceException<ImpError>(ImpError.Empty, "the CSV has no data rows");
        }
        var col = new Dictionary<string, int>();
        for (var i = 0; i < recs[0].Count; i++)
        {
            col[recs[0][i].Trim().ToLowerInvariant()] = i;
        }
        var nameIdx = First(col, "name", "title", "summary");
        if (nameIdx < 0)
        {
            throw new ServiceException<ImpError>(ImpError.NoName, "the CSV must have a name or title column");
        }
        int descIdx = First(col, "description", "body", "details"), prioIdx = First(col, "priority"), stateIdx = First(col, "state", "status");
        var rows = new List<ImportRecord>();
        foreach (var rec in recs.Skip(1))
        {
            var name = Field(rec, nameIdx).Trim();
            if (name == "")
            {
                continue;
            }
            rows.Add(new ImportRecord(name, Field(rec, descIdx).Trim(), Field(rec, prioIdx).Trim(), Field(rec, stateIdx).Trim()));
        }
        return rows;
    }

    /// <summary>Chuẩn hoá giá trị độ ưu tiên về tập giá trị hợp lệ.</summary>
    private static string NormalizePriority(string p) => p.Trim().ToLowerInvariant() switch
    {
        "urgent" => "urgent",
        "high" => "high",
        "medium" or "med" => "medium",
        "low" => "low",
        _ => "none",
    };

    /// <summary>Chuyển các dòng nhập thành mảng JSON để lưu.</summary>
    private static string ToData(List<ImportRecord> rows)
    {
        var arr = new JsonArray();
        foreach (var r in rows)
        {
            var o = new JsonObject { ["name"] = r.Name };
            if (r.Description != "")
            {
                o["description"] = r.Description;
            }
            if (r.Priority != "")
            {
                o["priority"] = r.Priority;
            }
            if (r.State != "")
            {
                o["state"] = r.State;
            }
            arr.Add(o);
        }
        return new JsonObject { ["rows"] = arr }.ToJsonString();
    }

    /// <summary>Tạo lượt nhập từ file CSV và tạo các issue.</summary>
    public async Task<ImporterRow> CreateCsvAsync(string slug, Guid projectId, Guid userId, string filename, string text, CancellationToken ct)
    {
        var w = await EnsureAccessAsync(slug, projectId, userId, ct);
        var rows = ParseCsv(text);
        if (rows.Count == 0)
        {
            throw new ServiceException<ImpError>(ImpError.Empty, "the CSV has no data rows");
        }
        if (rows.Count > MaxRows)
        {
            throw new ServiceException<ImpError>(ImpError.BadFile, $"could not parse the CSV file: at most {MaxRows} rows are supported per import");
        }
        var im = new ImporterRow
        {
            Id = Guid.NewGuid(),
            Service = "csv",
            Status = "queued",
            Data = ToData(rows),
            TotalCount = rows.Count,
            SourceFilename = filename,
            ProjectId = projectId,
            WorkspaceId = w.Id,
            InitiatedById = userId,
            CreatedById = userId,
            UpdatedById = userId,
        };
        await store.CreateImporterAsync(im, ct);
        var ranInline = false;
        if (!queue.Enabled || !await queue.PublishImportAsync(new ImportPayload { ImporterId = im.Id.ToString() }, ct))
        {
            log.LogWarning("import enqueue unavailable, running inline importer_id={Id}", im.Id);
            try
            {
                await RunAsync(im.Id.ToString(), ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "inline import failed");
            }
            ranInline = true;
        }
        if (ranInline && await store.GetImporterAsync(im.Id, false, ct) is { } fresh)
        {
            return fresh;
        }
        im.Data = null;
        return im;
    }

    /// <summary>Liệt kê các lượt nhập của project.</summary>
    public async Task<IReadOnlyList<ImporterRow>> ListAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await EnsureAccessAsync(slug, projectId, userId, ct);
        return await store.ListImportersByProjectAsync(projectId, ct);
    }

    /// <summary>Lấy một lượt nhập của project; ném lỗi nếu không tìm thấy.</summary>
    public async Task<ImporterRow> GetAsync(string slug, Guid projectId, Guid userId, Guid id, CancellationToken ct)
    {
        await EnsureAccessAsync(slug, projectId, userId, ct);
        return await store.GetImporterByProjectAsync(projectId, id, ct) ?? throw new ServiceException<ImpError>(ImpError.NotFound, "import not found");
    }

    /// <summary>Processes an import job: one issue per parsed row, tracking progress and per-row failures.</summary>
    public async Task RunAsync(string importerId, CancellationToken ct)
    {
        if (!Guid.TryParse(importerId, out var id))
        {
            throw new ArgumentException("invalid importer id");
        }
        var im = await store.GetImporterAsync(id, true, ct);
        if (im is null)
        {
            log.LogWarning("import run: importer not found importer_id={Id}", importerId);
            return;
        }
        // Skip finished or in-flight jobs: a redelivered message must not replay from row zero (duplicate issues).
        if (im.Status is "completed" or "completed_with_errors" or "processing")
        {
            return;
        }
        if (im.ProjectId is not { } projectId)
        {
            im.Status = "failed";
            im.ErrorMessage = "import has no target project";
            await store.UpdateProgressAsync(im, ct);
            return;
        }

        var stateByName = new Dictionary<string, Guid>();
        foreach (var s in await states.ListByProjectAsync(projectId, ct))
        {
            stateByName[s.Name.Trim().ToLowerInvariant()] = s.Id;
        }

        im.Status = "processing";
        im.ProcessedCount = 0;
        im.ErrorCount = 0;
        im.ErrorMessage = null;
        await store.UpdateProgressAsync(im, ct);

        string? firstErr = null;
        var rows = (ResponseValues.Object(im.Data)?["rows"] as JsonArray) ?? [];
        foreach (var node in rows)
        {
            string S(string k) => node?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            Guid? stateId = null;
            var st = S("state");
            if (st != "" && stateByName.TryGetValue(st.Trim().ToLowerInvariant(), out var sid))
            {
                stateId = sid;
            }
            try
            {
                await writer.CreateAsync(im.WorkspaceId, projectId, im.InitiatedById, S("name"), S("description"), NormalizePriority(S("priority")), stateId, ct);
                im.ProcessedCount++;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                im.ErrorCount++;
                firstErr ??= e.Message;
            }
            await store.UpdateProgressAsync(im, ct);
        }
        im.Status = im.ProcessedCount == 0 ? "failed" : im.ErrorCount > 0 ? "completed_with_errors" : "completed";
        if (firstErr is not null)
        {
            im.ErrorMessage = $"{im.ErrorCount} row(s) failed; first error: {firstErr}";
        }
        await store.UpdateProgressAsync(im, ct);
    }
}
