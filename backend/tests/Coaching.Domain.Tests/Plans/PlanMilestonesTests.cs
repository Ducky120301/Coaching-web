using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F13 Task 3: mốc thay đổi giáo án phía học viên. "Hôm nay" 23/11/2026.</summary>
public sealed class PlanMilestonesTests
{
    private static readonly DateOnly Today = D(11, 23);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static DateTimeOffset At(DateOnly day, int hour = 8) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

    private static Phase Running(string name, DateOnly start)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(start, programHasRunning: false, startToday: false);
        return phase;
    }

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = Running(name, start);
        phase.End(endedOn, "Đạt mục tiêu");
        return phase;
    }

    private static PhaseVersionInfo V(Phase phase, int number, DateOnly effective, PhaseVersionStatus status, DateTimeOffset createdAt,
        params string[] changes) => new(phase.Id, number, effective, changes, status, createdAt);

    // @BR-f13-tien-do-hoc-vien-016: bản chờ / đang áp dụng / đã được thay là mốc; bản huỷ, không áp dụng không là mốc
    [Fact]
    public void BR016_Only_pending_and_applied_versions_after_the_first_are_milestones()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        var program = ProgramPhases.Of([phase], Today);

        var milestones = PlanMilestones.Of(program,
        [
            V(phase, 1, D(11, 10), PhaseVersionStatus.Applied, At(D(11, 10))),
            V(phase, 2, D(11, 20), PhaseVersionStatus.Applied, At(D(11, 19)), "Incline dumbbell press: 3 → 4 set"),
            V(phase, 3, D(11, 24), PhaseVersionStatus.Pending, At(D(11, 23)), "Machine shoulder press: 3 → 4 set"),
            V(phase, 4, D(11, 26), PhaseVersionStatus.Cancelled, At(D(11, 23)), "Bỏ buổi Legs"),
            V(phase, 5, D(11, 28), PhaseVersionStatus.NotApplied, At(D(11, 23)), "Thêm buổi Arms"),
        ]);

        Assert.Equal([D(11, 24), D(11, 20), D(11, 10)], milestones.Select(m => m.EffectiveDate));
        Assert.Equal([MilestoneKind.Changed, MilestoneKind.Changed, MilestoneKind.Published], milestones.Select(m => m.Kind));
    }

    // @BR-f13-tien-do-hoc-vien-016: phiên bản của phase không có trong danh sách (Nháp đã lọc) hoặc Đã lên lịch → không là mốc
    [Fact]
    public void BR016_Versions_of_phases_without_content_are_ignored()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        var program = ProgramPhases.Of([phase], Today);

        var milestones = PlanMilestones.Of(program, [new PhaseVersionInfo(Guid.NewGuid(), 2, D(11, 24), ["Lạ"], PhaseVersionStatus.Pending, At(Today))]);

        Assert.Equal([MilestoneKind.Published], milestones.Select(m => m.Kind));
    }

    // @BR-f13-tien-do-hoc-vien-017: ngày hiệu lực mới nhất trước, qua nhiều phase (phiên bản tạo đúng ngày bắt đầu phase đứng trước mốc phát hành
    // cùng ngày — F06b không cho hai phiên bản chờ/áp dụng cùng ngày hiệu lực)
    [Fact]
    public void BR017_Newest_effective_date_first_across_phases()
    {
        var phase1 = Ended("Accumulation 1", D(10, 13), D(11, 9));
        var phase2 = Running("Accumulation 2", D(11, 10));
        var program = ProgramPhases.Of([phase1, phase2], D(11, 28));

        var milestones = PlanMilestones.Of(program,
        [
            V(phase2, 2, D(11, 24), PhaseVersionStatus.Applied, At(D(11, 23)), "Machine shoulder press: 3 → 4 set"),
            V(phase2, 3, D(11, 28), PhaseVersionStatus.Pending, At(D(11, 27)), "Incline dumbbell press: 3 → 4 set"),
            V(phase2, 4, D(11, 10), PhaseVersionStatus.Applied, At(D(11, 10)), "Đổi mục tiêu"),
        ]);

        Assert.Equal(["Incline dumbbell press: 3 → 4 set", "Machine shoulder press: 3 → 4 set", "Đổi mục tiêu", "Phát hành phase 2: Accumulation 2.",
            "Phát hành phase 1: Accumulation 1."], milestones.Select(m => m.Lines[0]));
    }

    // @BR-f13-tien-do-hoc-vien-018: mỗi phase có nội dung có mốc phát hành ở ngày bắt đầu, kể cả khi chưa có phiên bản nào
    [Fact]
    public void BR018_Every_phase_with_content_has_a_published_milestone()
    {
        var phase = Running("Accumulation 2", D(11, 10));

        var milestone = PlanMilestones.Of(ProgramPhases.Of([phase], Today), []).Single();

        Assert.Equal((D(11, 10), MilestoneKind.Published, "Phát hành phase 1: Accumulation 2.", (DateTimeOffset?)null),
            (milestone.EffectiveDate, milestone.Kind, milestone.Lines.Single(), milestone.CreatedAt));
    }

    // @BR-f13-tien-do-hoc-vien-019: mốc phiên bản = dòng tóm tắt + thời điểm tạo; bỏ dòng thực đơn gốc; rỗng → "Cập nhật giáo án."
    [Fact]
    public void BR019_Changed_milestone_drops_the_original_menu_line()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        var created = At(D(11, 23));

        var milestones = PlanMilestones.Of(ProgramPhases.Of([phase], Today),
        [
            V(phase, 2, D(11, 24), PhaseVersionStatus.Pending, created, PhaseContentDiff.OriginalMenuLine),
        ]);

        Assert.Equal([PlanMilestones.GenericChange], milestones[0].Lines);
        Assert.Equal(created, milestones[0].CreatedAt);
    }

    // @BR-f13-tien-do-hoc-vien-019: dòng thực đơn gốc lẫn với dòng khác → chỉ bỏ dòng thực đơn gốc, giữ thứ tự các dòng còn lại
    [Fact]
    public void BR019_Changed_milestone_keeps_other_lines_in_order()
    {
        var phase = Running("Accumulation 2", D(11, 10));

        var milestones = PlanMilestones.Of(ProgramPhases.Of([phase], Today),
        [
            V(phase, 2, D(11, 24), PhaseVersionStatus.Pending, At(D(11, 23)), "Machine shoulder press: 3 → 4 set", PhaseContentDiff.OriginalMenuLine,
                "Bỏ buổi Legs"),
        ]);

        Assert.Equal(["Machine shoulder press: 3 → 4 set", "Bỏ buổi Legs"], milestones[0].Lines);
    }

    // @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018: phase Đã lên lịch không có mốc phát hành, phiên bản của nó không là mốc
    [Fact]
    public void BR016_Scheduled_phase_has_no_milestone()
    {
        var running = Running("Accumulation 2", D(11, 10));
        var scheduled = PhaseFixtures.Publishable(D(12, 8), name: "Intensification");
        scheduled.Publish(Today, programHasRunning: true, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, scheduled.Status);

        var milestones = PlanMilestones.Of(ProgramPhases.Of([running, scheduled], Today),
        [
            V(scheduled, 1, D(12, 8), PhaseVersionStatus.Pending, At(Today)),
            V(scheduled, 2, D(12, 9), PhaseVersionStatus.Pending, At(Today), "Đổi mục tiêu"),
        ]);

        Assert.Equal(["Phát hành phase 1: Accumulation 2."], milestones.Select(m => m.Lines[0]));
    }
}
