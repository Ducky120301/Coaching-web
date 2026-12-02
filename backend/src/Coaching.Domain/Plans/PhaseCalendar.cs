namespace Coaching.Domain.Plans;

/// <summary>Lịch của phase theo ngày nghiệp vụ (DateOnly, giờ Việt Nam do IClock quyết ngày hôm nay).</summary>
public static class PhaseCalendar
{
    // @BR-f05a-phase-buoi-tap-007: ngày kết thúc = bắt đầu + 7×số tuần − 1
    public static DateOnly EndDate(DateOnly start, int weeks) => start.AddDays(7 * weeks - 1);

    // @BR-f05a-phase-buoi-tap-006: tuần n là 7 ngày từ bắt đầu + 7×(n−1), không kéo về thứ Hai
    public static IReadOnlyList<(int Number, DateOnly Start, DateOnly End)> Weeks(DateOnly start, int weeks) =>
        Enumerable.Range(1, weeks)
            .Select(n => (n, start.AddDays(7 * (n - 1)), start.AddDays(7 * n - 1)))
            .ToList();
}
