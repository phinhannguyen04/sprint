using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>PokerStore</c> in Devlane.Infrastructure.</summary>
public interface IPokerStore
{
    /// <summary>Lấy vòng planning poker hiện tại của issue, bỏ qua các vòng đã huỷ.</summary>
    Task<PokerRound?> CurrentAsync(Guid issueId, CancellationToken ct);

    /// <summary>Tạo một vòng planning poker mới.</summary>
    Task CreateRoundAsync(PokerRound r, CancellationToken ct);

    /// <summary>Lưu trạng thái và kết quả của vòng poker.</summary>
    Task SaveRoundAsync(PokerRound r, CancellationToken ct);

    /// <summary>Lấy lịch sử các vòng đã chốt của issue, mới nhất trước.</summary>
    Task<List<PokerRound>> HistoryAsync(Guid issueId, int limit, CancellationToken ct);

    /// <summary>Ghi phiếu bầu của người dùng trong vòng, cập nhật nếu đã tồn tại.</summary>
    Task UpsertVoteAsync(Guid roundId, Guid userId, string value, CancellationToken ct);

    /// <summary>Xoá phiếu bầu của người dùng trong vòng.</summary>
    Task DeleteVoteAsync(Guid roundId, Guid userId, CancellationToken ct);

    /// <summary>Liệt kê các phiếu bầu của một vòng.</summary>
    Task<List<PokerVote>> VotesAsync(Guid roundId, CancellationToken ct);
}
