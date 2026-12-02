namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-007: đủ 4 trạng thái để F06 chỉ thêm chuyển trạng thái. F05 chỉ tạo <see cref="Draft"/>;
/// chồng ngày chỉ so với <see cref="Scheduled"/>/<see cref="Running"/>. Lưu dạng chuỗi.
/// </summary>
public enum PhaseStatus
{
    Draft,
    Scheduled,
    Running,
    Ended,
}
