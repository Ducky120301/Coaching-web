namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-004: quy tắc DUY NHẤT chọn phase tự chạy — dùng chung cho worker, đọc danh sách/chi tiết, phát hành,
/// kết thúc và lưu phase Đã lên lịch, nên kết quả không phụ thuộc đường nào chạy trước.
/// </summary>
public static class PhaseSchedule
{
    /// <summary>
    /// Phase sẽ chuyển Đã lên lịch → Đang chạy hôm nay trong chương trình có <paramref name="programPhases"/> (mọi phase của MỘT chương
    /// trình, kể cả thay đổi chưa lưu). null khi không có.
    /// </summary>
    public static Phase? NextToActivate(IReadOnlyList<Phase> programPhases, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(programPhases);

        // @BR-f06a-phat-hanh-vong-doi-016 @BR-f10-chuyen-phase-016 @ADR-f10-chuyen-phase-001: chương trình đang có phase sống (Đang chạy hoặc Tạm
        // dừng) → không phase nào tự chạy, kể cả đã quá hẹn
        if (programPhases.Any(p => p.Status.IsLive()))
            return null;

        // @BR-f06a-phat-hanh-vong-doi-015 @BR-f06a-phat-hanh-vong-doi-017: phase Đã lên lịch đã tới hẹn, hẹn sớm nhất (rồi theo Id) —
        // các phase đến hạn khác giữ Đã lên lịch
        return programPhases
            .Where(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .FirstOrDefault();
    }
}
