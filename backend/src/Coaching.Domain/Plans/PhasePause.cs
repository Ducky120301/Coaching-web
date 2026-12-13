using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f10-chuyen-phase-002: một khoảng tạm dừng của phase (entity con, bảng PhasePauses) — từ <see cref="PausedOn"/> (gồm) tới
/// <see cref="ResumedOn"/> (không gồm); <see cref="ResumedOn"/> null = đang dừng. Chỉ <see cref="Phase"/> tạo / đóng khoảng dừng.
/// </summary>
public sealed class PhasePause : Entity<Guid>
{
    public Guid PhaseId { get; private set; }

    public DateOnly PausedOn { get; private set; }

    public DateOnly? ResumedOn { get; private set; }

    public bool IsOpen => ResumedOn is null;

    private PhasePause() { }

    private PhasePause(Guid id) : base(id) { }

    // @BR-f10-chuyen-phase-015: ngày tạm dừng là hôm nay
    internal static PhasePause Start(Guid phaseId, DateOnly pausedOn) =>
        new(Guid.CreateVersion7()) { PhaseId = phaseId, PausedOn = pausedOn };
}
