using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhasePauseTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @ADR-f10-chuyen-phase-002: Đang chạy → Tạm dừng; ngày tạm dừng là hôm nay; mở một khoảng dừng
    [Fact]
    public void BR014_Pausing_a_running_phase_opens_a_pause_from_today()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var transition = phase2.Pause(D(12, 4));

        Assert.Equal(new PhaseTransition(PhaseStatus.Running, PhaseStatus.Paused, D(11, 10), null), transition);
        Assert.Equal((PhaseStatus.Paused, (DateOnly?)D(12, 4)), (phase2.Status, phase2.PausedSince));
        var pause = Assert.Single(phase2.Pauses);
        Assert.Equal((D(12, 4), (DateOnly?)null, true), (pause.PausedOn, pause.ResumedOn, pause.IsOpen));
        Assert.Equal(D(12, 7), phase2.EndDate); // khoảng đang mở chưa tính ngày nào (Task 3 tính khi tiếp tục)
    }

    // @BR-f10-chuyen-phase-014: chỉ phase Đang chạy — Tạm dừng / Nháp / Đã lên lịch → phase.pause_not_running, phase giữ nguyên
    [Fact]
    public void BR014_Only_running_phases_can_be_paused()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var paused = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        paused.Pause(D(12, 1));

        Assert.Equal("phase.pause_not_running", ErrorOf(() => draft.Pause(D(12, 4))));
        Assert.Equal("phase.pause_not_running", ErrorOf(() => scheduled.Pause(D(12, 4))));
        Assert.Equal("phase.pause_not_running", ErrorOf(() => paused.Pause(D(12, 4))));
        Assert.Equal((PhaseStatus.Draft, PhaseStatus.Scheduled), (draft.Status, scheduled.Status));
        Assert.Equal(D(12, 1), Assert.Single(paused.Pauses).PausedOn);
    }

    // @ADR-f10-chuyen-phase-001: phase sống = Đang chạy hoặc Tạm dừng
    [Theory]
    [InlineData(PhaseStatus.Draft, false)]
    [InlineData(PhaseStatus.Scheduled, false)]
    [InlineData(PhaseStatus.Running, true)]
    [InlineData(PhaseStatus.Paused, true)]
    [InlineData(PhaseStatus.Ended, false)]
    public void ADR001_Live_means_running_or_paused(PhaseStatus status, bool live) => Assert.Equal(live, status.IsLive());

    // @BR-f10-chuyen-phase-016: chương trình có phase Tạm dừng → phase Đã lên lịch đã tới (quá) ngày hẹn không tự chạy
    [Fact]
    public void BR016_Scheduled_phase_does_not_start_while_another_phase_is_paused()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        phase2.Pause(D(12, 1));

        Assert.Null(PhaseSchedule.NextToActivate([phase2, phase3], D(12, 9)));
    }

    // @BR-f10-chuyen-phase-017: phòng thủ Domain — bắt đầu từ hôm nay trở về trước khi chương trình có phase sống → publish_running_exists
    [Fact]
    public void BR017_Publishing_from_today_is_rejected_while_the_program_has_a_live_phase()
    {
        var phase3 = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 4));

        Assert.Equal("phase.publish_running_exists", ErrorOf(() => phase3.Publish(D(12, 4), programHasRunning: true, startToday: false)));
        Assert.Equal(PhaseStatus.Draft, phase3.Status);
    }

    // @ADR-f10-chuyen-phase-001: phase Tạm dừng khoá sửa trực tiếp như phase Đang chạy
    [Fact]
    public void ADR001_Paused_phase_is_not_editable()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase2.Pause(D(12, 1));

        Assert.Equal("phase.not_editable", ErrorOf(phase2.EnsureEditable));
    }
}
