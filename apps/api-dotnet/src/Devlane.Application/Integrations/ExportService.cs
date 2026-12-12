using System.Text.Json.Nodes;
using Devlane.Application.Common;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Integrations;
using Devlane.Domain.Projects;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Integrations;

/// <summary>Xuất work item ra Excel bằng ClosedXML.</summary>
public sealed class ExportService(IImportExportStore store, WorkspaceService wss, ProjectService projects, IStateStore states, ISpreadsheetWriter spreadsheets)
{
    private const int PageSize = 500;

    /// <summary>Lấy workspace mà người dùng là thành viên, chuyển lỗi sang lỗi xuất dữ liệu.</summary>
    private async Task<Workspace> MemberAsync(string slug, Guid userId, CancellationToken ct)
    {
        try
        {
            return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace;
        }
        catch (ServiceException<WsError> e) when (e.Code == WsError.NotFound)
        {
            throw new ServiceException<ExpError>(ExpError.Workspace);
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<ExpError>(ExpError.Forbidden);
        }
    }

    /// <summary>Xuất issue của các project được chọn ra file và lưu lịch sử xuất.</summary>
    public async Task<(string Filename, byte[] Data)> ExportIssuesAsync(string slug, Guid userId, IReadOnlyList<Guid> projectIds, string? name, CancellationToken ct)
    {
        var w = await MemberAsync(slug, userId, ct);
        if (projectIds.Count == 0)
        {
            throw new ServiceException<ExpError>(ExpError.NoProjects);
        }
        var projs = new List<Project>();
        foreach (var pid in projectIds)
        {
            try
            {
                projs.Add((await projects.GetWithRoleAsync(slug, pid, userId, ct)).Project);
            }
            catch (ServiceException<ProjectError>)
            {
                throw new ServiceException<ExpError>(ExpError.ProjectNotFound);
            }
        }
        var data = await BuildWorkbookAsync(projs, ct);
        await store.CreateExporterAsync(new ExporterRow
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = "issue_exports",
            Provider = "xlsx",
            Status = "completed",
            WorkspaceId = w.Id,
            InitiatedById = userId,
            Filters = new JsonObject { ["project_ids"] = new JsonArray(projectIds.Select(p => (JsonNode)p.ToString()).ToArray()) }.ToJsonString(),
        }, ct);
        return ("devlane-issues-export.xlsx", data);
    }

    /// <summary>Liệt kê lịch sử xuất dữ liệu của workspace.</summary>
    public async Task<IReadOnlyList<ExporterRow>> ListHistoryAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await MemberAsync(slug, userId, ct);
        return await store.ListExportersAsync(w.Id, ct);
    }

    /// <summary>Guards a cell against formula injection: text starting with = + - @ tab or CR is prefixed with a quote.</summary>
    public static string Neutralize(string s) => s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + s : s;

    /// <summary>Định dạng ngày theo yyyy-MM-dd, rỗng nếu không có.</summary>
    private static string Date(DateTime? d) => d is null ? "" : d.Value.ToString("yyyy-MM-dd");

    /// <summary>Dựng file bảng tính chứa issue của các project.</summary>
    private async Task<byte[]> BuildWorkbookAsync(List<Project> projs, CancellationToken ct)
    {
        string[] headers = ["Project", "ID", "Title", "State", "Priority", "Start Date", "Due Date", "Created At"];
        var rows = new List<IReadOnlyList<string>>();
        foreach (var p in projs)
        {
            var stateName = (await states.ListByProjectAsync(p.Id, ct)).ToDictionary(s => s.Id, s => s.Name);
            for (var offset = 0; ; offset += PageSize)
            {
                var batch = await store.ListIssuesForExportAsync(p.Id, offset, PageSize, ct);
                foreach (var iss in batch)
                {
                    string[] values =
                    [
                        p.Name, $"{p.Identifier}-{iss.SequenceId}", iss.Name, iss.StateId is { } sid && stateName.TryGetValue(sid, out var sn) ? sn : "",
                        iss.Priority ?? "", Date(iss.StartDate), Date(iss.TargetDate), iss.CreatedAt.ToString("yyyy-MM-dd"),
                    ];
                    rows.Add(values.Select(Neutralize).ToArray());
                }
                if (batch.Count < PageSize)
                {
                    break;
                }
            }
        }
        return spreadsheets.Write("Issues", headers, rows);
    }
}
