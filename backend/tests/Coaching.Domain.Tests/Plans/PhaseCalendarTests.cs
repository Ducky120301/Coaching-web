using System.Globalization;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseCalendarTests
{
    // @BR-f05a-phase-buoi-tap-006: tuần n = 7 ngày từ ngày bắt đầu + 7×(n−1) — bắt đầu thứ Ba thì tuần là thứ Ba → thứ Hai
    [Fact]
    public void BR006_Week_n_is_the_7_day_block_from_start_plus_7_times_n_minus_1()
    {
        var weeks = PhaseCalendar.Weeks(new DateOnly(2026, 11, 10), 4);

        Assert.Equal(4, weeks.Count);
        Assert.Equal((1, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 16)), weeks[0]);
        Assert.Equal((2, new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 23)), weeks[1]);
        Assert.Equal((4, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7)), weeks[3]);
        Assert.Equal(DayOfWeek.Tuesday, weeks[0].Start.DayOfWeek); // không kéo về thứ Hai 09/11
    }

    // @BR-f05a-phase-buoi-tap-007
    [Theory]
    [InlineData("2026-11-10", 4, "2026-12-07")]
    [InlineData("2026-12-29", 2, "2027-01-11")]
    [InlineData("2026-11-10", 1, "2026-11-16")]
    public void BR007_End_date_is_start_plus_7_times_weeks_minus_1(string start, int weeks, string end) =>
        Assert.Equal(DateOnly.Parse(end, CultureInfo.InvariantCulture),
            PhaseCalendar.EndDate(DateOnly.Parse(start, CultureInfo.InvariantCulture), weeks));
}
