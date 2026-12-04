namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007: đọc lịch sử đổi trạng thái của một phase từ AuditLogs (cũ → mới). Không kiểm quyền — handler kiểm
/// phase thuộc coach trước khi gọi.
/// </summary>
public interface IPhaseHistoryReader
{
    Task<IReadOnlyList<PhaseHistoryItemDto>> ListAsync(Guid phaseId, CancellationToken ct = default);
}
