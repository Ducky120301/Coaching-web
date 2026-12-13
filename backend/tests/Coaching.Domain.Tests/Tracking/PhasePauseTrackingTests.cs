using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Domain.Tests.Plans;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhasePauseTrackingTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static StudentSnapshot Student(params PhaseSnapshot[] phases) => new()
    {
        Id = Guid.NewGuid(),
        FullName = "Hoàng Minh Đức",
        Email = "duc@example.com",
        SearchKey = "hoang minh duc duc@example.com",
        CoachingStatus = CoachingStatus.Active,
        AccountStatus = AccountStatus.Activated,
        Phases = phases,
    };

    private static PhaseSnapshot Phase2(PhaseStatus status, int weeks = 4, params PausePeriod[] pauses) =>
        new(Guid.NewGuid(), "Phase 2", status, D(11, 10), weeks, null, pauses);

    /// <summary>Phase 2 (10/11, 4 tuần) chỉ có buổi thứ Sáu, Đang chạy rồi Tạm dừng từ 04/12.</summary>
    private static Phase PausedFridayPhase()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, 1, "Phase 2"), ("Full body", 4, 1));
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false);
        phase.Pause(D(12, 4));
        return phase;
    }

    // @BR-f10-chuyen-phase-031: phase Tạm dừng (theo lịch còn 3 ngày, hoặc đã qua ngày kết thúc gốc) không vào "Sắp hết phase" / "Phase quá hạn"; vẫn là
    // phase hiện tại, vị trí "Tạm dừng từ 01/12"
    [Theory]
    [InlineData(12, 4)]
    [InlineData(12, 10)]
    public void BR031_Paused_phase_is_neither_ending_nor_overdue(int month, int day)
    {
        var phase = Phase2(PhaseStatus.Paused, 4, new PausePeriod(D(12, 1), null));

        var tasks = CoachTaskRules.Evaluate(Student(phase), D(month, day));

        Assert.DoesNotContain(tasks.Tasks, t => t.Kind is CoachTaskKind.Ending or CoachTaskKind.Overdue);
        Assert.Same(phase, tasks.CurrentPhase);
        Assert.Equal(new PhasePosition(PositionKind.Paused, Date: D(12, 1)), tasks.Position);
    }

    // @BR-f10-chuyen-phase-032: gia hạn tới 14/12, hôm nay 08/12 → "Sắp hết phase" còn 6 ngày
    [Fact]
    public void BR032_Days_left_follow_the_extended_end()
    {
        var tasks = CoachTaskRules.Evaluate(Student(Phase2(PhaseStatus.Running, 5)), D(12, 8));

        Assert.Equal(6, Assert.Single(tasks.Tasks, t => t.Kind == CoachTaskKind.Ending).Days);
    }

    // @BR-f10-chuyen-phase-031 @BR-f10-chuyen-phase-032: đã dừng 5 ngày (kết thúc 12/12), hôm nay 10/12 → còn 2 ngày, không quá hạn; hôm nay 07/12 → còn 5
    [Theory]
    [InlineData(10, 2)]
    [InlineData(7, 5)]
    public void BR032_Days_left_follow_the_end_moved_by_pauses(int day, int left)
    {
        var phase = Phase2(PhaseStatus.Running, 4, new PausePeriod(D(11, 17), D(11, 22)));

        var tasks = CoachTaskRules.Evaluate(Student(phase), D(12, day));

        Assert.Equal(D(12, 12), phase.EndDate);
        Assert.Equal(left, Assert.Single(tasks.Tasks, t => t.Kind == CoachTaskKind.Ending).Days);
        Assert.DoesNotContain(tasks.Tasks, t => t.Kind == CoachTaskKind.Overdue);
    }

    // @BR-f10-chuyen-phase-023: phase dừng từ 04/12, hôm nay 09/12 → lịch dự kiến không có buổi nào trong 04/12–08/12 (buổi thứ Sáu 04/12 không bị tính),
    // không theo dõi chỉ số ngày dừng; tiến độ tuần 4 không có buổi dự kiến
    [Fact]
    public void BR023_Paused_days_have_no_planned_session()
    {
        var phase = PausedFridayPhase();

        var schedule = PlannedSchedule.Of(phase, [], D(12, 9));
        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(12, 9));

        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 8)));
        Assert.True(schedule.IsPausedOn(D(12, 5)));
        Assert.Equal(CheckInMetric.None, schedule.DailyMetricsOn(D(12, 5)));
        Assert.Equal(new[] { 1, 1, 1, 0 }, progress.Weeks.Select(w => w.Sessions.Planned));
        Assert.Equal((D(12, 1), D(12, 12)), (progress.Weeks[3].From, progress.Weeks[3].To));
    }

    // @BR-f10-chuyen-phase-023: buổi thứ Sáu 27/11 (đang chạy) dời sang 05/12 (đang dừng) — buổi dời TỚI một ngày nằm trong khoảng dừng không được tính là buổi dự kiến (không thành "bỏ lỡ")
    [Fact]
    public void BR023_Session_moved_into_pause_window_is_not_planned()
    {
        var phase = PausedFridayPhase();
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 27), D(12, 5)) };

        var schedule = PlannedSchedule.Of(phase, moves, D(12, 9));

        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 8)));
    }
}
