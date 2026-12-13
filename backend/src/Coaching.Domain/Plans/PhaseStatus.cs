namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-007: trạng thái phase, lưu dạng chuỗi. @ADR-f10-chuyen-phase-001: thêm <see cref="Paused"/> (Tạm dừng ↔ Đang chạy);
/// "phase sống" = <see cref="Running"/> hoặc <see cref="Paused"/> (<see cref="PhaseStatusExtensions.IsLive"/>).
/// </summary>
public enum PhaseStatus
{
    Draft,
    Scheduled,
    Running,
    Paused,
    Ended,
}
