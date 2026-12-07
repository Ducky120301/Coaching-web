using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PlannedScheduleTests
{
    private static readonly Guid Coach = Guid.NewGuid();

    /// <summary>Phase 2 từ thứ Ba 10/11, 4 tuần: T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower; phát hành ngày <paramref name="today"/> (Bản 1).</summary>
    private static Phase Running(DateOnly today)
    {
        var phase = PhaseFixtures.Publishable(D(11, 10), name: "Phase 2");
        phase.Publish(today, programHasRunning: false, startToday: false, new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)), Coach);
        return phase;
    }

    // @ADR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-019: lịch mỗi ngày theo phiên bản hiệu lực ngày đó (Phase.VersionOn) — Bản 2 từ thứ Tư 18/11
    // bỏ buổi thứ Sáu → tuần 2 còn 4 buổi, tuần 1 vẫn 5
    [Fact]
    public void ADR003_Sessions_follow_the_version_in_effect_on_each_day()
    {
        var phase = Running(D(11, 18));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = 4 },
            D(11, 18), "Bỏ buổi thứ Sáu", D(11, 18), Coach, new DateTimeOffset(2026, 11, 18, 9, 0, 0, TimeSpan.FromHours(7)));

        var schedule = PlannedSchedule.Of(phase, [], D(11, 24));

        Assert.Equal(5, schedule.Sessions(D(11, 10), D(11, 16)).Count);
        Assert.Equal(new[] { D(11, 17), D(11, 19), D(11, 21), D(11, 23) }, schedule.Sessions(D(11, 17), D(11, 23)).Select(s => s.Date));
        Assert.Equal("Pull", schedule.Sessions(D(11, 17), D(11, 17)).Single().Name);
    }

    // @ADR-f08-dashboard-tien-do-003: phase chưa có phiên bản (dựng trước F06b / seed) → nội dung hiện tại
    [Fact]
    public void ADR003_Phase_without_versions_uses_its_current_content()
    {
        var phase = PhaseFixtures.Publishable(D(11, 10), name: "Phase 2");
        typeof(Phase).GetProperty(nameof(Phase.Status))!.SetValue(phase, PhaseStatus.Running);

        Assert.Equal(5, PlannedSchedule.Of(phase, [], D(11, 24)).Sessions(D(11, 10), D(11, 16)).Count);
    }

    // @ADR-f08-dashboard-tien-do-002 @ADR-f08-dashboard-tien-do-003: buổi dời vẫn là một buổi, xét theo ngày mới
    [Fact]
    public void ADR003_A_moved_session_counts_once_on_its_new_day()
    {
        var phaseId = Guid.NewGuid();
        var schedule = PlannedSchedule.Fixed(phaseId, D(11, 23), D(12, 20),
            new PlanContent([new WeeklySession(5, "Lower")], CheckInMetric.Weight, ActivityTargets.Empty),
            [SessionMove.Create(phaseId, D(12, 5), D(12, 7)), SessionMove.Create(Guid.NewGuid(), D(11, 28), D(11, 30))]);

        Assert.Empty(schedule.Sessions(D(12, 5), D(12, 6)));
        Assert.Equal(new PlannedSession(D(12, 7), "Lower"), Assert.Single(schedule.Sessions(D(12, 7), D(12, 7))));
        Assert.Equal(4, schedule.Sessions(D(11, 23), D(12, 20)).Count);
    }

    // @ADR-f08-dashboard-tien-do-003 (BR-f08-dashboard-tien-do-029): phase đang chạy giữ ngày quá hạn tới khi coach kết thúc; đã kết thúc → tới EndedOn
    [Fact]
    public void ADR003_Running_phase_keeps_overdue_days_and_an_ended_phase_stops_at_its_end()
    {
        Assert.Equal(D(12, 10), PlannedSchedule.LastDayOf(PhaseStatus.Running, D(11, 10), 4, null, D(12, 10)));
        Assert.Equal(D(12, 7), PlannedSchedule.LastDayOf(PhaseStatus.Running, D(11, 10), 4, null, D(12, 1)));
        Assert.Equal(D(12, 7), PlannedSchedule.LastDayOf(PhaseStatus.Ended, D(11, 10), 4, D(12, 7), D(12, 10)));
        Assert.Equal(D(12, 1), PlannedSchedule.LastDayOf(PhaseStatus.Ended, D(11, 10), 4, D(12, 1), D(12, 10)));
        Assert.Equal(D(12, 7), PlannedSchedule.LastDayOf(PhaseStatus.Scheduled, D(11, 10), 4, null, D(12, 10)));
    }

    // @ADR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-006: chỉ số hằng ngày = theo dõi trừ vòng eo (hằng tuần); ngoài phase → không có
    [Fact]
    public void ADR003_Daily_metrics_exclude_the_weekly_waist_and_days_outside_the_phase()
    {
        var phaseId = Guid.NewGuid();
        PlannedSchedule With(CheckInMetric metrics) =>
            PlannedSchedule.Fixed(phaseId, D(11, 23), D(12, 20), new PlanContent([], metrics, ActivityTargets.Empty), []);

        Assert.Equal(CheckInMetric.Weight, With(CheckInMetric.Weight | CheckInMetric.Waist).DailyMetricsOn(D(12, 6)));
        Assert.Equal(CheckInMetric.None, With(CheckInMetric.Waist).DailyMetricsOn(D(12, 6)));
        Assert.Equal(CheckInMetric.None, With(CheckInMetric.Weight).DailyMetricsOn(D(11, 22)));
        Assert.Equal(CheckInMetric.None, With(CheckInMetric.Weight).DailyMetricsOn(D(12, 21)));
    }
}
