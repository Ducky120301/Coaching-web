namespace Coaching.Domain.Plans;

/// <summary>
/// Lịch của phase theo ngày nghiệp vụ — giữ cho test F05a; code nghiệp vụ dùng <see cref="PhaseTimeline"/> (@ADR-f10-chuyen-phase-002).
/// </summary>
public static class PhaseCalendar
{
    // @BR-f05a-phase-buoi-tap-007
    public static DateOnly EndDate(DateOnly start, int weeks) => PhaseTimeline.Of(start, weeks).EndDate;

    // @BR-f05a-phase-buoi-tap-006
    public static IReadOnlyList<(int Number, DateOnly Start, DateOnly End)> Weeks(DateOnly start, int weeks) =>
        PhaseTimeline.Of(start, weeks).WeekRanges().Select(w => (w.Number, w.Start, w.End)).ToList();
}
