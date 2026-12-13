namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-002: quy tắc học viên thấy phase nào — một chỗ cho mọi query phía học viên. Danh sách truyền vào là mọi phase của
/// CHÍNH học viên (handler đã lọc theo học viên trong token).
/// </summary>
public static class StudentPhases
{
    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp không hiện dưới bất kỳ hình thức nào, kể cả tên và ngày bắt đầu.</summary>
    public static bool IsVisible(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return phase.Status != PhaseStatus.Draft;
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-001: học viên xem được nội dung giáo án của phase Đang chạy, Tạm dừng hoặc Đã kết thúc.
    /// @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch chỉ có tên và ngày hẹn — không có nội dung.
    /// </summary>
    public static bool HasContent(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return phase.Status is PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended;
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-004: phase hiện tại = phase Đang chạy hoặc Tạm dừng; không có thì phase Đã lên lịch hẹn sớm nhất; không có nữa thì
    /// phase Đã kết thúc có ngày kết thúc thực tế muộn nhất; null = chỉ có phase Nháp hoặc chưa có phase nào.
    /// </summary>
    public static Phase? Current(IReadOnlyList<Phase> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status.IsLive())
            ?? phases.Where(p => p.Status == PhaseStatus.Scheduled).OrderBy(p => p.StartDate).ThenBy(p => p.Id).FirstOrDefault()
            ?? phases.Where(p => p.Status == PhaseStatus.Ended).OrderByDescending(p => p.EndedOn).ThenByDescending(p => p.StartDate).FirstOrDefault();
    }

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch hẹn sớm nhất khác phase hiện tại — học viên biết tên và ngày bắt đầu đã hẹn.</summary>
    public static Phase? Upcoming(IReadOnlyList<Phase> phases, Phase? current)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.Where(p => p.Status == PhaseStatus.Scheduled && !ReferenceEquals(p, current))
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id).FirstOrDefault();
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-002: ngày hẹn đã tới mà phase hiện tại còn sống (Đang chạy/Tạm dừng) → phase sắp tới bắt đầu khi phase hiện tại kết
    /// thúc (phase không tự kết thúc — BR-37/BR-39 PRD).
    /// </summary>
    public static bool WaitsForCurrent(Phase upcoming, Phase? current, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(upcoming);
        return upcoming.StartDate <= today && current is not null && current.Status.IsLive();
    }
}
