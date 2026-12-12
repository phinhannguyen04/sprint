using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Api.Contracts.EpicsEstimates;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.EpicsEstimates;

/// <summary>Epics (is_epic work items), estimate systems, project intake (triage inbox) and backlog-refinement planning poker.</summary>
public abstract class EpicsEstimatesControllerBase : ApiControllerBase
{
    /// <summary>Chuyển các điểm ước lượng trong body thành đầu vào của service, null nếu không gửi.</summary>
    protected static List<EstimatePointInput>? Points(List<EstimatePointRequest?>? points) => points?.Select(p => p is null
        ? throw new BadBody("Invalid request", "points must contain only objects")
        : new EstimatePointInput(p.Key ?? 0, p.Value ?? "", p.Description ?? "")).ToList();
    /// <summary>Lấy trường name bắt buộc từ body.</summary>
    protected static string RequiredName(string? n)
    {
        return string.IsNullOrEmpty(n) ? throw new BadBody("Invalid request", "name is required") : n;
    }
    protected const string PokerFailed = "Planning poker request failed";
    /// <summary>Lấy trường value bắt buộc từ body.</summary>
    protected static string RequiredValue(string? v) => string.IsNullOrEmpty(v) ? throw new BadBody("Invalid request") : v;
    /// <summary>Chuyển tham số trạng thái thành danh sách mã trạng thái intake.</summary>
    protected static int[]? StatusFilter(string? v) => v switch
    {
        "pending" => [IntakeStatus.Pending],
        "snoozed" => [IntakeStatus.Snoozed],
        "accepted" => [IntakeStatus.Accepted],
        "declined" => [IntakeStatus.Declined],
        "duplicate" => [IntakeStatus.Duplicate],
        _ => null,
    };
}
