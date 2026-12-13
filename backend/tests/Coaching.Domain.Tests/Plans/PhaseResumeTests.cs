using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseResumeTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    /// <summary>Phase 2 (10/11, 4 tuần, buổi Push thứ Hai) Đang chạy rồi Tạm dừng từ <paramref name="pausedOn"/>.</summary>
    private static Phase PausedOn(DateOnly pausedOn)
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.Pause(pausedOn);
        return phase;
    }

    /// <summary>Phase 2 (10/11, 4 tuần) chỉ có buổi "Full body" thứ Sáu, Đang chạy.</summary>
    private static Phase RunningWithFriday()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, 1, "Phase 2"), ("Full body", 4, 1));
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false);
        return phase;
    }

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020: dừng 04/12, tiếp tục 09/12 → dừng 5 ngày, kết thúc dự kiến 07/12 → 12/12; Đang chạy,
    // khoảng dừng đóng ở ngày tiếp tục
    [Fact]
    public void BR020_Resuming_moves_the_planned_end_by_the_paused_days()
    {
        var phase = PausedOn(D(12, 4));

        var resumed = phase.Resume(D(12, 9));

        Assert.Equal(new PhaseTransition(PhaseStatus.Paused, PhaseStatus.Running, D(11, 10), null), resumed.Transition);
        Assert.Equal((5, D(12, 7), D(12, 12)), (resumed.PausedDays, resumed.PreviousEnd, resumed.NewEnd));
        Assert.Equal((PhaseStatus.Running, D(12, 12), (DateOnly?)null), (phase.Status, phase.EndDate, phase.PausedSince));
        var pause = Assert.Single(phase.Pauses);
        Assert.Equal((D(12, 4), (DateOnly?)D(12, 9)), (pause.PausedOn, pause.ResumedOn));
    }

    // @BR-f10-chuyen-phase-020: dừng và tiếp tục cùng ngày → 0 ngày, kết thúc dự kiến giữ 07/12
    [Fact]
    public void BR020_Pausing_and_resuming_the_same_day_moves_nothing()
    {
        var phase = PausedOn(D(12, 4));

        var resumed = phase.Resume(D(12, 4));

        Assert.Equal((0, D(12, 7)), (resumed.PausedDays, phase.EndDate));
    }

    // @BR-f10-chuyen-phase-020: dừng 3 ngày rồi lần sau dừng 2 ngày → kết thúc dự kiến lùi tổng 5 ngày
    [Fact]
    public void BR020_Pauses_add_up()
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.Pause(D(11, 20));
        phase.Resume(D(11, 23));
        phase.Pause(D(12, 8));

        phase.Resume(D(12, 10));

        Assert.Equal((5, D(12, 12)), (phase.Timeline.PausedDays, phase.EndDate));
    }

    // @BR-f10-chuyen-phase-018: chỉ phase Tạm dừng — Đang chạy / Đã lên lịch / Nháp → phase.resume_not_paused (cả khi xem trước)
    [Fact]
    public void BR018_Only_paused_phases_can_be_resumed()
    {
        var running = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var draft = PhaseLifecycleFixtures.Draft("Phase 4", D(12, 8));

        Assert.Equal("phase.resume_not_paused", ErrorOf(() => running.Resume(D(12, 9))));
        Assert.Equal("phase.resume_not_paused", ErrorOf(() => running.PlanResume(D(12, 9))));
        Assert.Equal("phase.resume_not_paused", ErrorOf(() => scheduled.Resume(D(12, 9))));
        Assert.Equal("phase.resume_not_paused", ErrorOf(() => draft.Resume(D(12, 9))));
        Assert.Equal(PhaseStatus.Running, running.Status);
    }

    // @BR-f10-chuyen-phase-021: buổi thứ Sáu 04/12 (ngày dừng) chuyển sang 09/12; buổi trước ngày dừng giữ nguyên; ngày sau lùi theo lịch gốc
    [Fact]
    public void BR021_Remaining_sessions_move_by_the_paused_days()
    {
        var phase = RunningWithFriday();
        phase.Pause(D(12, 4));

        phase.Resume(D(12, 9));

        Assert.Equal("Full body", phase.SessionOn(D(11, 27))?.Name);
        Assert.Null(phase.SessionOn(D(12, 4)));
        Assert.Equal("Full body", phase.SessionOn(D(12, 9))?.Name);
        Assert.Null(phase.SessionOn(D(12, 11))); // 11/12 theo lịch gốc là 06/12 (Chủ nhật)
        Assert.Null(phase.SessionOn(D(12, 13))); // sau ngày kết thúc dự kiến mới 12/12
    }

    // @BR-f10-chuyen-phase-021: dừng 20/11 → 25/11 giữa tuần 2 → tuần 2 vẫn đủ 7 ngày tập, kết thúc 28/11; tuần 3 bắt đầu 29/11
    [Fact]
    public void BR021_A_week_with_a_pause_still_has_7_training_days()
    {
        var phase = PausedOn(D(11, 20));

        phase.Resume(D(11, 25));

        Assert.Equal(new PhaseWeek(2, D(11, 17), D(11, 28), 5), phase.Timeline.WeekRange(2));
        Assert.Equal(D(11, 29), phase.Timeline.WeekRange(3).Start);
        Assert.Equal(new PhaseWeek(1, D(11, 10), D(11, 16)), phase.Timeline.WeekRange(1));
    }

    // @BR-f10-chuyen-phase-022 @ADR-f10-chuyen-phase-008: bản chờ hiệu lực 06/12 (từ ngày dừng 04/12 trở đi) → tiếp tục 09/12 → 11/12; trong lúc
    // dừng không bản chờ nào được áp dụng; Bản 1 không đổi
    [Fact]
    public void BR022_Pending_version_from_the_pause_day_moves_by_the_paused_days()
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản chờ" }, D(12, 6), "Đổi mục tiêu", D(12, 3), Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(7)));
        phase.Pause(D(12, 4));

        Assert.Null(phase.ApplyDueVersion(D(12, 7)));
        phase.Resume(D(12, 9));

        Assert.Equal(D(12, 11), phase.PendingVersion!.EffectiveDate);
        Assert.Equal(D(11, 10), phase.CurrentVersion!.EffectiveDate);
    }

    // @BR-f10-chuyen-phase-022: bản đã áp dụng trước khi dừng (03/12) không đổi
    [Fact]
    public void BR022_Version_applied_before_the_pause_is_unchanged()
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản mới" }, D(12, 3), "Đổi mục tiêu", D(12, 3), Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(7)));
        phase.Pause(D(12, 4));

        phase.Resume(D(12, 9));

        var applied = phase.Versions.Single(v => v.Number == 2);
        Assert.Equal((PhaseVersionStatus.Applied, D(12, 3)), (applied.Status, applied.EffectiveDate));
    }

    // @BR-f10-chuyen-phase-019: xem trước lịch nếu tiếp tục hôm nay — ngày kết thúc mới + buổi còn lại; phase không đổi
    [Fact]
    public void BR019_Plan_resume_shows_the_new_end_and_remaining_sessions_without_changing_the_phase()
    {
        var phase = RunningWithFriday();
        phase.Pause(D(12, 4));

        var plan = phase.PlanResume(D(12, 9));

        Assert.Equal((D(12, 9), 5, D(12, 12)), (plan.ResumeOn, plan.PausedDays, plan.NewEndDate));
        Assert.Equal(new[] { new ResumeSession(D(12, 9), "Full body") }, plan.Sessions);
        Assert.Equal((PhaseStatus.Paused, D(12, 7)), (phase.Status, phase.EndDate));
    }

    // @ADR-f10-chuyen-phase-002: khoảng đang mở chưa tính ngày nào trong Timeline; TimelineOn(hôm nay) tính tới hôm qua
    [Fact]
    public void ADR002_Open_pause_counts_up_to_yesterday_when_asked_for_today()
    {
        var phase = PausedOn(D(12, 4));

        Assert.Equal(D(12, 7), phase.EndDate);
        var asOf = phase.TimelineOn(D(12, 9));
        Assert.Equal(D(12, 12), asOf.EndDate);
        Assert.True(asOf.IsPausedOn(D(12, 8)));
        Assert.False(asOf.IsPausedOn(D(12, 9)));
        Assert.Null(phase.SessionOn(D(12, 7))); // ngày đang dừng không có buổi
    }
}
