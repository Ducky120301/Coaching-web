namespace Coaching.Domain.Plans;

/// <summary>@BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-029: kết quả gia hạn — số tuần thêm, ngày kết thúc dự kiến trước / sau.</summary>
public sealed record PhaseExtension(int WeeksAdded, DateOnly PreviousEnd, DateOnly NewEnd);
