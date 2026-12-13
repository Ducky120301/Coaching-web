using Coaching.Domain.Plans;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F11: phase học viên thấy và phase hiện tại. "Hôm nay" mặc định 30/11/2026.</summary>
public sealed class StudentPhasesTests
{
    private static readonly DateOnly Today = D(11, 30);

    private static Phase Draft(string name, DateOnly start) => PhaseFixtures.Draft(start, 4, 5, name);

    private static Phase Scheduled(string name, DateOnly start)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(Today, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    private static Phase Running(string name, DateOnly start)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(start, programHasRunning: false, startToday: false);
        return phase;
    }

    private static Phase Paused(string name, DateOnly start, DateOnly since)
    {
        var phase = Running(name, start);
        phase.Pause(since);
        return phase;
    }

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = Running(name, start);
        phase.End(endedOn, "Đạt mục tiêu");
        return phase;
    }

    // @BR-f11-hom-nay-lich-dinh-duong-001: phase Đang chạy, Tạm dừng, Đã kết thúc có nội dung cho học viên
    [Fact]
    public void BR001_Running_paused_and_ended_phases_show_their_content()
    {
        Assert.True(StudentPhases.HasContent(Running("Phase 1", D(11, 30))));
        Assert.True(StudentPhases.HasContent(Paused("Phase 1", D(11, 30), D(11, 30))));
        Assert.True(StudentPhases.HasContent(Ended("Phase 1", D(11, 2), D(11, 29))));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch thấy được (tên, ngày hẹn) nhưng không có nội dung
    [Fact]
    public void BR002_Scheduled_phase_is_visible_without_content()
    {
        var phase = Scheduled("Phase 3", D(12, 8));

        Assert.True(StudentPhases.IsVisible(phase));
        Assert.False(StudentPhases.HasContent(phase));
        Assert.Same(phase, StudentPhases.Current([phase]));
        Assert.Equal(D(12, 8), phase.StartDate);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002: phase 3 hẹn 08/12, hôm nay 10/12, phase 2 vẫn đang chạy → phase 3 bắt đầu khi phase hiện tại kết thúc
    [Fact]
    public void BR002_Scheduled_phase_past_its_date_waits_for_the_current_phase()
    {
        var phase2 = Running("Phase 2", D(11, 2));
        var phase3 = Scheduled("Phase 3", D(12, 8));
        var phases = new[] { phase2, phase3 };

        var current = StudentPhases.Current(phases);
        var upcoming = StudentPhases.Upcoming(phases, current);

        Assert.Same(phase2, current);
        Assert.Same(phase3, upcoming);
        Assert.True(StudentPhases.WaitsForCurrent(upcoming!, current, D(12, 10)));
        Assert.False(StudentPhases.WaitsForCurrent(upcoming!, current, D(12, 7)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp không hiện — không thấy được, không là phase hiện tại hay sắp tới
    [Fact]
    public void BR003_Draft_phase_never_shows()
    {
        var phase1 = Running("Phase 1", D(11, 30));
        var phase2 = Draft("Phase 2", D(12, 28));
        var phases = new[] { phase1, phase2 };

        Assert.False(StudentPhases.IsVisible(phase2));
        Assert.False(StudentPhases.HasContent(phase2));
        Assert.Same(phase1, StudentPhases.Current(phases));
        Assert.Null(StudentPhases.Upcoming(phases, phase1));
        Assert.Null(StudentPhases.Current([Draft("Phase 1", D(12, 7))]));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: phase sống trước — Phase 1 Đã kết thúc, Phase 2 Đang chạy, Phase 3 Đã lên lịch → Phase 2
    [Fact]
    public void BR004_Live_phase_is_current()
    {
        var phase2 = Running("Phase 2", D(11, 30));
        var phases = new[] { Ended("Phase 1", D(11, 2), D(11, 29)), phase2, Scheduled("Phase 3", D(12, 28)) };

        Assert.Same(phase2, StudentPhases.Current(phases));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: phase Tạm dừng cũng là phase hiện tại
    [Fact]
    public void BR004_Paused_phase_is_current()
    {
        var paused = Paused("Phase 2", D(11, 16), D(11, 30));

        Assert.Same(paused, StudentPhases.Current([Ended("Phase 1", D(10, 12), D(11, 15)), paused]));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: không có phase sống → phase Đã lên lịch hẹn sớm nhất (Phase 3 08/12 trước Phase 4 05/01); sắp tới là Phase 4
    [Fact]
    public void BR004_Earliest_scheduled_phase_is_current_without_a_live_phase()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));
        var phase4 = Scheduled("Phase 4", D(1, 5, 2027));
        var phases = new[] { Ended("Phase 2", D(11, 2), D(11, 29)), phase4, phase3 };

        var current = StudentPhases.Current(phases);

        Assert.Same(phase3, current);
        Assert.Same(phase4, StudentPhases.Upcoming(phases, current));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: chỉ còn phase Đã kết thúc → phase kết thúc gần nhất
    [Fact]
    public void BR004_Latest_ended_phase_is_current_when_nothing_else()
    {
        var latest = Ended("Phase 2", D(11, 2), D(11, 29));

        Assert.Same(latest, StudentPhases.Current([Ended("Phase 1", D(10, 5), D(11, 1)), latest]));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: chỉ có phase Nháp → không có phase hiện tại (học viên biết coach đang chuẩn bị giáo án)
    [Fact]
    public void BR004_No_current_phase_with_only_drafts()
    {
        Assert.Null(StudentPhases.Current([Draft("Phase 1", D(12, 7))]));
        Assert.Null(StudentPhases.Current([]));
    }
}
