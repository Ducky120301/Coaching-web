using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>
/// F10 Task 1 (prefactor): PhaseTimeline là nguồn duy nhất của ngày kết thúc dự kiến, tuần n, ngày tập — chưa có khoảng tạm dừng nên kết quả y
/// hệt PhaseCalendar (@ADR-f10-chuyen-phase-002, Task 3 thêm khoảng dừng).
/// </summary>
public sealed class PhaseTimelineTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    // @BR-f05a-phase-buoi-tap-007 @ADR-f10-chuyen-phase-002: 10/11 + 4 tuần → 07/12
    [Fact]
    public void ADR002_End_date_is_start_plus_7_weeks_minus_1()
    {
        var timeline = PhaseTimeline.Of(D(11, 10), 4);

        Assert.Equal(D(12, 7), timeline.EndDate);
        Assert.Equal(PhaseCalendar.EndDate(D(11, 10), 4), timeline.EndDate);
    }

    // @BR-f05a-phase-buoi-tap-006: tuần n = 7 ngày từ ngày bắt đầu + 7×(n−1)
    [Fact]
    public void ADR002_Week_ranges_follow_the_start_date()
    {
        var weeks = PhaseTimeline.Of(D(11, 10), 4).WeekRanges();

        Assert.Equal(new[]
        {
            new PhaseWeek(1, D(11, 10), D(11, 16)),
            new PhaseWeek(2, D(11, 17), D(11, 23)),
            new PhaseWeek(3, D(11, 24), D(11, 30)),
            new PhaseWeek(4, D(12, 1), D(12, 7)),
        }, weeks);
    }

    // CoachTaskRules / tiến độ F08: ngày quá hạn vẫn có tuần (tuần 5 của phase 4 tuần — BR-f08-dashboard-tien-do-029)
    [Theory]
    [InlineData(11, 10, 1)]
    [InlineData(11, 16, 1)]
    [InlineData(11, 17, 2)]
    [InlineData(12, 7, 4)]
    [InlineData(12, 8, 5)]
    public void ADR002_Week_of_a_day(int month, int day, int week) =>
        Assert.Equal(week, PhaseTimeline.Of(D(11, 10), 4).WeekOf(D(month, day)));

    // Ngày trước ngày bắt đầu không là ngày tập; chưa có ngày dừng thì ngày tập k = bắt đầu + k (ngày lịch giữ nguyên)
    [Fact]
    public void ADR002_Training_day_of_a_calendar_day()
    {
        var timeline = PhaseTimeline.Of(D(11, 10), 4);

        Assert.Null(timeline.TrainingDayOf(D(11, 9)));
        Assert.Null(timeline.WeekOf(D(11, 9)));
        Assert.Null(timeline.ScheduleDateOf(D(11, 9)));
        Assert.Equal(5, timeline.TrainingDayOf(D(11, 15)));
        Assert.Equal(D(11, 15), timeline.ScheduleDateOf(D(11, 15)));
        Assert.Equal(D(11, 15), timeline.DateOfTrainingDay(5));
    }

    // Phase.EndDate và Phase.SessionOn đi qua Timeline — kết quả như trước prefactor
    [Fact]
    public void ADR002_Phase_end_date_and_session_by_day_use_the_timeline()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10)), ("Push", 0, 1)); // Push thứ Hai

        Assert.Equal(phase.Timeline.EndDate, phase.EndDate);
        Assert.Equal("Push", phase.SessionOn(D(11, 16))?.Name); // 16/11/2026 là thứ Hai
        Assert.Null(phase.SessionOn(D(11, 17)));
        Assert.Null(phase.SessionOn(D(12, 14))); // thứ Hai sau ngày kết thúc dự kiến 07/12
        Assert.Null(phase.SessionOn(D(11, 9))); // trước ngày bắt đầu
    }
}
