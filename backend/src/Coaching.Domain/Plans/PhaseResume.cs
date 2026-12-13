namespace Coaching.Domain.Plans;

/// <summary>@BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-029: kết quả tiếp tục — số ngày đã dừng, ngày kết thúc dự kiến trước / sau.</summary>
public sealed record PhaseResume(PhaseTransition Transition, int PausedDays, DateOnly PreviousEnd, DateOnly NewEnd);

/// <summary>Một buổi còn lại sau khi lùi lịch.</summary>
public sealed record ResumeSession(DateOnly Date, string Name);

/// <summary>@BR-f10-chuyen-phase-019: lịch nếu tiếp tục vào <see cref="ResumeOn"/> — ngày kết thúc dự kiến mới và các buổi còn lại.</summary>
public sealed record ResumePlan(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSession> Sessions);
