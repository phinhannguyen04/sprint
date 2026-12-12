using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClosedXML.Excel;
using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Projects;
using Devlane.Api.Models;
using Devlane.Api.Services;

namespace Devlane.Api.Features.Integrations;

public enum ImpError { Workspace, Forbidden, NotFound, BadFile, NoName, Empty }

public sealed class ImportException(ImpError code, string message) : Exception(message)
{
    public ImpError Code { get; } = code;
}

public sealed record ImportRecord(string Name, string Description, string Priority, string State);

/// <summary>RFC 4180 reader matching Go encoding/csv defaults used by the importer (TrimLeadingSpace, ragged rows allowed, empty lines skipped).</summary>
public static class CsvReader
{
    public static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var i = 0; var n = text.Length; var line = 1;
        if (n > 0 && text[0] == '﻿') i = 1;
        while (i < n)
        {
            // skip blank lines
            if (text[i] == '\r' || text[i] == '\n') { if (text[i] == '\n') line++; i++; continue; }
            var row = new List<string>();
            while (true)
            {
                while (i < n && (text[i] == ' ' || text[i] == '\t')) i++; // TrimLeadingSpace
                var sb = new StringBuilder();
                if (i < n && text[i] == '"')
                {
                    var startLine = line;
                    i++;
                    var closed = false;
                    while (i < n)
                    {
                        if (text[i] == '"')
                        {
                            if (i + 1 < n && text[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                            i++; closed = true; break;
                        }
                        if (text[i] == '\n') line++;
                        sb.Append(text[i++]);
                    }
                    if (!closed) throw new FormatException($"record on line {startLine}; parse error on line {line}, column 0: extraneous or missing \" in quoted-field");
                    if (i < n && text[i] != ',' && text[i] != '\r' && text[i] != '\n')
                        throw new FormatException($"parse error on line {line}, column {i}: extraneous or missing \" in quoted-field");
                }
                else
                {
                    while (i < n && text[i] != ',' && text[i] != '\r' && text[i] != '\n')
                    {
                        if (text[i] == '"') throw new FormatException($"parse error on line {line}, column {i}: bare \" in non-quoted field");
                        sb.Append(text[i++]);
                    }
                }
                row.Add(sb.ToString());
                if (i < n && text[i] == ',') { i++; continue; }
                break;
            }
            if (i < n && text[i] == '\r') i++;
            if (i < n && text[i] == '\n') { i++; line++; }
            rows.Add(row);
        }
        return rows;
    }
}

/// <summary>Creates import rows through the Issues feature's IssueService (same path as Go's issues.Create: activity, notifications, webhooks).</summary>
public sealed class ImportIssueWriter(IDbConnectionFactory db, Features.Issues.IssueService issues)
{
    public async Task CreateAsync(Guid workspaceId, Guid projectId, Guid userId, string name, string description, string priority, Guid? stateId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var slug = await c.ExecuteScalarAsync<string>("SELECT slug FROM workspaces WHERE id = :p_id", new { p_id = workspaceId.ToString() })
                   ?? throw new InvalidOperationException("workspace not found");
        await issues.CreateAsync(slug, projectId, userId, name, description, priority, stateId, null, null, null, null, null, false, ct);
    }
}

/// <summary>Port of service.ImporterService (CSV only).</summary>
public sealed class ImporterService(ImportExportStore store, WorkspaceService wss, ProjectStore projects, StateStore states, ImportIssueWriter writer,
    IQueuePublisher queue, ILogger<ImporterService> log)
{
    private const int MaxRows = 5000;

    private async Task<Workspace> EnsureAccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        Workspace w;
        try { (w, _) = await wss.GetWithRoleAsync(slug, userId, ct); }
        catch (WorkspaceException e) when (e.Code == WsError.NotFound) { throw new ImportException(ImpError.Workspace, "workspace not found"); }
        catch (WorkspaceException) { throw new ImportException(ImpError.Forbidden, "you do not have access to this project"); }
        if (!await projects.IsInWorkspaceAsync(projectId, w.Id, ct)) throw new ImportException(ImpError.NotFound, "import not found");
        return w;
    }

    private static string Field(List<string> rec, int idx) => idx < 0 || idx >= rec.Count ? "" : rec[idx];
    private static int First(Dictionary<string, int> col, params string[] names)
    {
        foreach (var n in names) if (col.TryGetValue(n, out var i)) return i;
        return -1;
    }

    public static List<ImportRecord> ParseCsv(string text)
    {
        List<List<string>> recs;
        try { recs = CsvReader.Parse(text); }
        catch (FormatException e) { throw new ImportException(ImpError.BadFile, "could not parse the CSV file: " + e.Message); }
        if (recs.Count == 0) throw new ImportException(ImpError.Empty, "the CSV has no data rows");
        var col = new Dictionary<string, int>();
        for (var i = 0; i < recs[0].Count; i++) col[recs[0][i].Trim().ToLowerInvariant()] = i;
        var nameIdx = First(col, "name", "title", "summary");
        if (nameIdx < 0) throw new ImportException(ImpError.NoName, "the CSV must have a name or title column");
        int descIdx = First(col, "description", "body", "details"), prioIdx = First(col, "priority"), stateIdx = First(col, "state", "status");
        var rows = new List<ImportRecord>();
        foreach (var rec in recs.Skip(1))
        {
            var name = Field(rec, nameIdx).Trim();
            if (name == "") continue;
            rows.Add(new ImportRecord(name, Field(rec, descIdx).Trim(), Field(rec, prioIdx).Trim(), Field(rec, stateIdx).Trim()));
        }
        return rows;
    }

    private static string NormalizePriority(string p) => p.Trim().ToLowerInvariant() switch
    {
        "urgent" => "urgent", "high" => "high", "medium" or "med" => "medium", "low" => "low", _ => "none",
    };

    private static string ToData(List<ImportRecord> rows)
    {
        var arr = new JsonArray();
        foreach (var r in rows)
        {
            var o = new JsonObject { ["name"] = r.Name };
            if (r.Description != "") o["description"] = r.Description;
            if (r.Priority != "") o["priority"] = r.Priority;
            if (r.State != "") o["state"] = r.State;
            arr.Add(o);
        }
        return new JsonObject { ["rows"] = arr }.ToJsonString();
    }

    public async Task<ImporterRow> CreateCsvAsync(string slug, Guid projectId, Guid userId, string filename, string text, CancellationToken ct)
    {
        var w = await EnsureAccessAsync(slug, projectId, userId, ct);
        var rows = ParseCsv(text);
        if (rows.Count == 0) throw new ImportException(ImpError.Empty, "the CSV has no data rows");
        if (rows.Count > MaxRows) throw new ImportException(ImpError.BadFile, $"could not parse the CSV file: at most {MaxRows} rows are supported per import");
        var im = new ImporterRow
        {
            Id = Guid.NewGuid(), Service = "csv", Status = "queued", Data = ToData(rows), TotalCount = rows.Count, SourceFilename = filename,
            ProjectId = projectId, WorkspaceId = w.Id, InitiatedById = userId, CreatedById = userId, UpdatedById = userId,
        };
        await store.CreateImporterAsync(im, ct);
        var ranInline = false;
        if (!queue.Enabled || !await queue.PublishImportAsync(new ImportPayload { ImporterId = im.Id.ToString() }, ct))
        {
            log.LogWarning("import enqueue unavailable, running inline importer_id={Id}", im.Id);
            try { await RunAsync(im.Id.ToString(), ct); } catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "inline import failed"); }
            ranInline = true;
        }
        if (ranInline && await store.GetImporterAsync(im.Id, false, ct) is { } fresh) return fresh;
        im.Data = null;
        return im;
    }

    public async Task<IReadOnlyList<ImporterRow>> ListAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await EnsureAccessAsync(slug, projectId, userId, ct);
        return await store.ListImportersByProjectAsync(projectId, ct);
    }

    public async Task<ImporterRow> GetAsync(string slug, Guid projectId, Guid userId, Guid id, CancellationToken ct)
    {
        await EnsureAccessAsync(slug, projectId, userId, ct);
        return await store.GetImporterByProjectAsync(projectId, id, ct) ?? throw new ImportException(ImpError.NotFound, "import not found");
    }

    /// <summary>Processes an import job: one issue per parsed row, tracking progress and per-row failures.</summary>
    public async Task RunAsync(string importerId, CancellationToken ct)
    {
        if (!Guid.TryParse(importerId, out var id)) throw new ArgumentException("invalid importer id");
        var im = await store.GetImporterAsync(id, true, ct);
        if (im is null) { log.LogWarning("import run: importer not found importer_id={Id}", importerId); return; }
        // Skip finished or in-flight jobs: a redelivered message must not replay from row zero (duplicate issues).
        if (im.Status is "completed" or "completed_with_errors" or "processing") return;
        if (im.ProjectId is not { } projectId) { im.Status = "failed"; im.ErrorMessage = "import has no target project"; await store.UpdateProgressAsync(im, ct); return; }

        var stateByName = new Dictionary<string, Guid>();
        foreach (var s in await states.ListByProjectAsync(projectId, ct)) stateByName[s.Name.Trim().ToLowerInvariant()] = s.Id;

        im.Status = "processing"; im.ProcessedCount = 0; im.ErrorCount = 0; im.ErrorMessage = null;
        await store.UpdateProgressAsync(im, ct);

        string? firstErr = null;
        var rows = (IJ.Obj(im.Data)?["rows"] as JsonArray) ?? [];
        foreach (var node in rows)
        {
            string S(string k) => node?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            Guid? stateId = null;
            var st = S("state");
            if (st != "" && stateByName.TryGetValue(st.Trim().ToLowerInvariant(), out var sid)) stateId = sid;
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
        if (firstErr is not null) im.ErrorMessage = $"{im.ErrorCount} row(s) failed; first error: {firstErr}";
        await store.UpdateProgressAsync(im, ct);
    }
}

/// <summary>Consumes the imports queue (Go: queue.HandleImport).</summary>
public sealed class ImportQueueHandler(IServiceProvider sp) : IQueueHandler
{
    public string Queue => Queues.Imports;

    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskImportRun) return;
        var p = doc.RootElement.GetProperty("payload").Deserialize<ImportPayload>()!;
        await sp.GetRequiredService<ImporterService>().RunAsync(p.ImporterId, ct);
    }
}

public enum ExpError { Workspace, Forbidden, ProjectNotFound, NoProjects }

public sealed class ExportException(ExpError code) : Exception(code.ToString())
{
    public ExpError Code { get; } = code;
}

/// <summary>Port of service.ExportService; the workbook is built with ClosedXML (Go used excelize).</summary>
public sealed class ExportService(ImportExportStore store, WorkspaceService wss, ProjectService projects, StateStore states, IDbConnectionFactory db)
{
    private const int PageSize = 500;

    private sealed class IssueRow
    {
        public string Name { get; set; } = "";
        public string? Priority { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? TargetDate { get; set; }
        public int SequenceId { get; set; }
        public Guid? StateId { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    private async Task<Workspace> MemberAsync(string slug, Guid userId, CancellationToken ct)
    {
        try { return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace; }
        catch (WorkspaceException e) when (e.Code == WsError.NotFound) { throw new ExportException(ExpError.Workspace); }
        catch (WorkspaceException) { throw new ExportException(ExpError.Forbidden); }
    }

    public async Task<(string Filename, byte[] Data)> ExportIssuesAsync(string slug, Guid userId, IReadOnlyList<Guid> projectIds, string? name, CancellationToken ct)
    {
        var w = await MemberAsync(slug, userId, ct);
        if (projectIds.Count == 0) throw new ExportException(ExpError.NoProjects);
        var projs = new List<Project>();
        foreach (var pid in projectIds)
        {
            try { projs.Add((await projects.GetWithRoleAsync(slug, pid, userId, ct)).Project); }
            catch (ProjectException) { throw new ExportException(ExpError.ProjectNotFound); }
        }
        var data = await BuildWorkbookAsync(projs, ct);
        await store.CreateExporterAsync(new ExporterRow
        {
            Id = Guid.NewGuid(), Name = name, Type = "issue_exports", Provider = "xlsx", Status = "completed", WorkspaceId = w.Id, InitiatedById = userId,
            Filters = new JsonObject { ["project_ids"] = new JsonArray(projectIds.Select(p => (JsonNode)p.ToString()).ToArray()) }.ToJsonString(),
        }, ct);
        return ("devlane-issues-export.xlsx", data);
    }

    public async Task<IReadOnlyList<ExporterRow>> ListHistoryAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await MemberAsync(slug, userId, ct);
        return await store.ListExportersAsync(w.Id, ct);
    }

    /// <summary>Guards a cell against formula injection: text starting with = + - @ tab or CR is prefixed with a quote.</summary>
    public static string Neutralize(string s) => s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + s : s;

    private static string Date(DateTime? d) => d is null ? "" : d.Value.ToString("yyyy-MM-dd");

    private async Task<byte[]> BuildWorkbookAsync(List<Project> projs, CancellationToken ct)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Issues");
        string[] headers = ["Project", "ID", "Title", "State", "Priority", "Start Date", "Due Date", "Created At"];
        for (var i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).SetValue(headers[i]);
        var row = 2;
        foreach (var p in projs)
        {
            var stateName = (await states.ListByProjectAsync(p.Id, ct)).ToDictionary(s => s.Id, s => s.Name);
            for (var offset = 0; ; offset += PageSize)
            {
                IReadOnlyList<IssueRow> batch;
                using (var c = await db.OpenAsync(ct))
                    batch = (await c.QueryAsync<IssueRow>(
                        @"SELECT name, priority, start_date, target_date, sequence_id, state_id, created_at FROM issues
                          WHERE project_id = :p_proj AND deleted_at IS NULL AND archived_at IS NULL AND is_draft = 0
                          ORDER BY sort_order ASC, created_at DESC OFFSET :p_off ROWS FETCH NEXT :p_n ROWS ONLY",
                        new { p_proj = p.Id.ToString(), p_off = offset, p_n = PageSize })).AsList();
                foreach (var iss in batch)
                {
                    string[] values =
                    [
                        p.Name, $"{p.Identifier}-{iss.SequenceId}", iss.Name, iss.StateId is { } sid && stateName.TryGetValue(sid, out var sn) ? sn : "",
                        iss.Priority ?? "", Date(iss.StartDate), Date(iss.TargetDate), iss.CreatedAt.ToString("yyyy-MM-dd"),
                    ];
                    for (var c = 0; c < values.Length; c++) ws.Cell(row, c + 1).SetValue(Neutralize(values[c]));
                    row++;
                }
                if (batch.Count < PageSize) break;
            }
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
