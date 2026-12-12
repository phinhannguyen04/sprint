using Devlane.Application.Common;
using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

public sealed class IntakeService(ProjectService projects, IIntakeStore store)
{
    public const string NeedSnooze = "snooze requires a future date";
    public const string NeedDup = "duplicate requires a target work item";
    public const string BadDuplicate = "duplicate target must be a work item in this project";
    private static EeException NotFound => new(404, "Not found");

    /// <summary>Kiểm tra quyền và chuẩn bị hộp tiếp nhận của project trước khi truy vấn.</summary>
    private async Task<Guid> PrepareAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var intake = await store.GetOrCreateDefaultAsync(projectId, a.Workspace.Id, uid, ct);
        await store.BackfillDraftIssuesAsync(intake, projectId, a.Workspace.Id, ct);
        await store.WakeSnoozedAsync(projectId, ct);
        return intake;
    }

    /// <summary>Liệt kê các mục intake kèm thông tin tóm tắt của issue.</summary>
    public async Task<List<IntakeIssueResponse>> ListAsync(string slug, Guid projectId, Guid uid, int[]? statuses, CancellationToken ct)
    {
        await PrepareAsync(slug, projectId, uid, ct);
        var rows = await store.ListAsync(projectId, statuses, ct);
        var sums = await store.IssueSummariesAsync(rows.Select(r => r.IssueId), ct);
        var outp = new List<IntakeIssueResponse>();
        foreach (var r in rows)
        {
            if (!sums.TryGetValue(r.IssueId, out var s))
            {
                continue; // issue hard-deleted out from under the row
            }
            outp.Add(r.ToResponse() with
            {
                Issue = new IntakeIssueSummaryResponse
                {
                    Id = s.Id,
                    Name = s.Name,
                    SequenceId = s.SequenceId,
                    Priority = s.Priority ?? "",
                    CreatedAt = ResponseValues.Utc(s.CreatedAt),
                },
            });
        }
        return outp;
    }

    /// <summary>Đếm số mục intake đang chờ xử lý của project.</summary>
    public async Task<long> PendingCountAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await PrepareAsync(slug, projectId, uid, ct);
        return await store.CountPendingAsync(projectId, ct);
    }

    /// <summary>Lấy một mục intake thuộc project; ném lỗi nếu không tìm thấy.</summary>
    private async Task<IntakeRow> ItemAsync(string slug, Guid projectId, Guid itemId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var it = await store.GetAsync(itemId, ct);
        if (it is null || it.ProjectId != projectId)
        {
            throw NotFound;
        }
        return it;
    }

    /// <summary>Chấp nhận một mục intake.</summary>
    public async Task AcceptAsync(string slug, Guid projectId, Guid itemId, Guid uid, CancellationToken ct)
    {
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        if (!await store.AcceptAsync(it.Id, it.IssueId, uid, ct))
        {
            throw new EeException(500, "Intake request failed");
        }
    }

    /// <summary>Từ chối một mục intake.</summary>
    public async Task DeclineAsync(string slug, Guid projectId, Guid itemId, Guid uid, CancellationToken ct)
    {
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStatus.Declined, null, null, uid, ct);
    }

    /// <summary>Tạm hoãn một mục intake đến một thời điểm trong tương lai.</summary>
    public async Task SnoozeAsync(string slug, Guid projectId, Guid itemId, Guid uid, DateTime till, CancellationToken ct)
    {
        if (till <= DateTime.UtcNow)
        {
            throw new EeException(400, NeedSnooze);
        }
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStatus.Snoozed, till, null, uid, ct);
    }

    /// <summary>Đánh dấu mục intake là trùng với một issue khác trong project.</summary>
    public async Task DuplicateAsync(string slug, Guid projectId, Guid itemId, Guid uid, Guid dup, CancellationToken ct)
    {
        if (dup == Guid.Empty)
        {
            throw new EeException(400, NeedDup);
        }
        if (!await store.IssueInProjectAsync(dup, projectId, ct))
        {
            throw new EeException(400, BadDuplicate);
        }
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStatus.Duplicate, null, dup, uid, ct);
    }
}
