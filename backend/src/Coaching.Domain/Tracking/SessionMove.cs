using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-002: học viên dời buổi dự kiến của <see cref="FromDate"/> sang <see cref="ToDate"/> (mỗi phase mỗi ngày gốc tối đa một
/// dòng — UX_SessionMoves_PhaseId_FromDate). Buổi dời vẫn là một buổi, được xét theo ngày mới. F11 thêm lệnh dời và kiểm "cùng tuần, ngày đích
/// chưa có buổi" (F11 BR-82).
/// </summary>
public sealed class SessionMove : AggregateRoot<Guid>
{
    public Guid PhaseId { get; private set; }

    public DateOnly FromDate { get; private set; }

    public DateOnly ToDate { get; private set; }

    private SessionMove() { }

    private SessionMove(Guid id) : base(id) { }

    public static SessionMove Create(Guid phaseId, DateOnly from, DateOnly to)
    {
        if (phaseId == Guid.Empty)
            throw new DomainException("session_move.phase_required", "Dời buổi phải thuộc một phase.");
        if (from == to)
            throw new DomainException(SessionMoveCodes.SameDay, "Ngày mới phải khác ngày dự kiến.");
        return new SessionMove(Guid.CreateVersion7()) { PhaseId = phaseId, FromDate = from, ToDate = to };
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-017 @ADR-f11-hom-nay-lich-dinh-duong-003: dời tiếp buổi đã dời — sửa ngày mới, giữ ngày gốc (một dòng mỗi ngày gốc).
    /// Ngày mới trùng ngày gốc là huỷ dời (xoá dòng — BR-f11-hom-nay-lich-dinh-duong-018), không đi qua đây.
    /// </summary>
    public void Retarget(DateOnly to)
    {
        if (to == FromDate)
            throw new DomainException(SessionMoveCodes.SameDay, "Ngày mới phải khác ngày dự kiến.");
        ToDate = to;
    }
}
