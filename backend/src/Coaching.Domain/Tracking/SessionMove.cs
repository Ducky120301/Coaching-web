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
            throw new DomainException("session_move.same_day", "Ngày mới phải khác ngày dự kiến.");
        return new SessionMove(Guid.CreateVersion7()) { PhaseId = phaseId, FromDate = from, ToDate = to };
    }
}
