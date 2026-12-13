namespace Coaching.Application.Plans;

/// <summary>@ADR-f10-chuyen-phase-003: một phase Đã lên lịch bị lùi trong đề xuất (tên để coach đọc).</summary>
public sealed record ShiftItemDto(Guid PhaseId, string Name, DateOnly PreviousStart, DateOnly NewStart);

/// <summary>@BR-f10-chuyen-phase-019: một buổi còn lại sau khi lùi lịch.</summary>
public sealed record ResumeSessionDto(DateOnly Date, string Name);

/// <summary>
/// @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-021: GET …/resume-preview — lịch nếu tiếp tục hôm nay (giờ VN). Shifts: đề
/// xuất lùi các phase Đã lên lịch bị chồng (Task 4 điền; Task 3 luôn rỗng).
/// </summary>
public sealed record ResumePreviewDto(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSessionDto> RemainingSessions,
    IReadOnlyList<ShiftItemDto> Shifts);

/// <summary>@ADR-f10-chuyen-phase-002: một khoảng tạm dừng của phase (ResumedOn null = đang dừng).</summary>
public sealed record PausePeriodDto(DateOnly PausedOn, DateOnly? ResumedOn);

/// <summary>@ADR-f10-chuyen-phase-003: một dòng của đề xuất lùi coach đã xem và xác nhận (gửi lại trong lệnh gia hạn / tiếp tục).</summary>
public sealed record ConfirmedShiftDto(Guid PhaseId, DateOnly NewStart);

/// <summary>@BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: GET …/extend-preview — ngày kết thúc mới và đề xuất lùi các phase Đã lên lịch bị chồng.</summary>
public sealed record ShiftPreviewDto(DateOnly NewEndDate, IReadOnlyList<ShiftItemDto> Shifts);

/// <summary>
/// @BR-f10-chuyen-phase-006 @ADR-f10-chuyen-phase-004: kết luận mới nhất + lúc sửa cuối (giờ VN) + tên coach sửa cuối (admin — PUT …/conclusion, tổng kết).
/// </summary>
public sealed record PhaseConclusionDto(string Conclusion, DateTimeOffset? UpdatedAt, string? UpdatedBy);
