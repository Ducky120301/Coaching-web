using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseExtendTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-010: phase 4 tuần Đang chạy gia hạn 1 tuần → 5 tuần, kết thúc 07/12 → 14/12
    [Fact]
    public void BR010_Extending_adds_whole_weeks_to_the_planned_end()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var extension = phase2.Extend(1, D(12, 4));

        Assert.Equal(new PhaseExtension(1, D(12, 7), D(12, 14)), extension);
        Assert.Equal((5, D(12, 14)), (phase2.Weeks, phase2.EndDate));
    }

    // @BR-f10-chuyen-phase-010: phase đã tạm dừng 5 ngày (kết thúc 12/12) gia hạn 1 tuần → 19/12
    [Fact]
    public void BR010_Extending_counts_from_the_end_moved_by_pauses()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase2.Pause(D(11, 17));
        phase2.Resume(D(11, 22));

        Assert.Equal(D(12, 19), phase2.Extend(1, D(12, 4)).NewEnd);
    }

    // @BR-f10-chuyen-phase-008: Tạm dừng / Nháp / Đã lên lịch → phase.extend_not_running, số tuần giữ nguyên
    [Fact]
    public void BR008_Only_running_phases_can_be_extended()
    {
        var paused = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        paused.Pause(D(12, 1));
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Equal("phase.extend_not_running", ErrorOf(() => paused.Extend(1, D(12, 4))));
        Assert.Equal("phase.extend_not_running", ErrorOf(() => draft.Extend(1, D(12, 4))));
        Assert.Equal("phase.extend_not_running", ErrorOf(() => scheduled.Extend(1, D(12, 4))));
        Assert.Equal((4, 4, 4), (paused.Weeks, draft.Weeks, scheduled.Weeks));
    }

    // @BR-f10-chuyen-phase-009: 50 + 2 = 52 được; 51 + 2 = 53 → phase.extend_over_max; 0 hoặc âm → phase.extend_weeks_invalid
    [Fact]
    public void BR009_Extension_is_1_to_52_weeks_and_at_most_52_in_total()
    {
        var fifty = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10), 50);
        var fiftyOne = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10), 51);
        var four = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        fifty.Extend(2, D(12, 4));

        Assert.Equal(52, fifty.Weeks);
        Assert.Equal("phase.extend_over_max", ErrorOf(() => fiftyOne.Extend(2, D(12, 4))));
        Assert.Equal("phase.extend_weeks_invalid", ErrorOf(() => four.Extend(0, D(12, 4))));
        Assert.Equal("phase.extend_weeks_invalid", ErrorOf(() => four.Extend(-1, D(12, 4))));
        Assert.Equal((51, 4), (fiftyOne.Weeks, four.Weeks));
    }

    // @BR-f10-chuyen-phase-011: kết thúc 07/12; hôm nay 10/12 gia hạn 1 tuần → 14/12 được; hôm nay 20/12 → 14/12 trước hôm nay → phase.extend_end_past
    [Fact]
    public void BR011_New_end_must_not_be_before_today()
    {
        var overdue = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var tooLate = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        Assert.Equal(D(12, 14), overdue.Extend(1, D(12, 10)).NewEnd);
        Assert.Equal("phase.extend_end_past", ErrorOf(() => tooLate.Extend(1, D(12, 20))));
        Assert.Equal((4, D(12, 7)), (tooLate.Weeks, tooLate.EndDate));
    }
}
