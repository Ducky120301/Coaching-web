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

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020: ngày tiếp tục là hôm nay; số ngày dừng = ngày tiếp tục − ngày tạm dừng
    internal int Close(DateOnly resumedOn)
    {
        if (resumedOn < PausedOn)
            throw new DomainException(PhaseStateCodes.ResumeNotPaused, "Ngày tiếp tục không được trước ngày tạm dừng.");
        ResumedOn = resumedOn;
        return resumedOn.DayNumber - PausedOn.DayNumber;
    }

    /// <summary>Bản sao cho bản làm việc (Phase.CreateWorkingCopy) — không thuộc DbContext.</summary>
    internal PhasePause CopyFor(Guid phaseId) => new(Id) { PhaseId = phaseId, PausedOn = PausedOn, ResumedOn = ResumedOn };
}
