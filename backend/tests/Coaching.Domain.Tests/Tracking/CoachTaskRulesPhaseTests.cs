using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>"Hôm nay" 07/12/2026 (thứ Hai) trừ khi test nói khác.</summary>
public sealed class CoachTaskRulesPhaseTests
{
    private static readonly DateOnly Today = D(12, 7);

    // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày tới ngày kết thúc dự kiến → Sắp hết phase
    [Theory]
    [InlineData(11, 17, 4, true)]  // kết thúc 14/12 — còn 7 ngày
    [InlineData(11, 10, 4, true)]  // kết thúc 07/12 — còn 0 ngày
    [InlineData(12, 7, 1, true)]   // phase 1 tuần bắt đầu hôm nay — còn 6 ngày
    [InlineData(11, 18, 4, false)] // kết thúc 15/12 — còn 8 ngày
    [InlineData(11, 9, 4, false)]  // kết thúc 06/12 — đã qua
    public void BR001_Ending_when_zero_to_seven_days_are_left(int month, int day, int weeks, bool ending)
    {
        var tasks = CoachTaskRules.Evaluate(Student([Running(D(month, day), weeks)]), Today);

        Assert.Equal(ending, Kinds(tasks).Contains(CoachTaskKind.Ending));
    }

    // @BR-f08-dashboard-tien-do-001: Tạm dừng vẫn thuộc nhóm; đã kết thúc coaching thì không
    [Fact]
    public void BR001_Paused_student_is_ending_but_ended_coaching_is_not()
    {
        var running = Running(D(11, 13)); // kết thúc 10/12 — còn 3 ngày

        Assert.Contains(CoachTaskKind.Ending, Kinds(CoachTaskRules.Evaluate(Student([running], CoachingStatus.Paused, pausedSince: D(12, 1)), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student([running], CoachingStatus.Ended), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-002: qua ngày kết thúc dự kiến mà coach chưa kết thúc → Phase quá hạn; đúng ngày kết thúc / đã kết thúc → không
    [Fact]
    public void BR002_Overdue_after_the_planned_end_until_the_coach_ends_it()
    {
        var running = Running(D(11, 10)); // kết thúc dự kiến 07/12

        var overdue = CoachTaskRules.Evaluate(Student([running]), D(12, 9)).Tasks.Single(t => t.Kind == CoachTaskKind.Overdue);
        Assert.Equal(2, overdue.Days);
        Assert.DoesNotContain(CoachTaskKind.Overdue, Kinds(CoachTaskRules.Evaluate(Student([running]), D(12, 7))));
        Assert.DoesNotContain(CoachTaskKind.Overdue,
            Kinds(CoachTaskRules.Evaluate(Student([Ended(D(11, 10), D(12, 7), "Phase 2")]), D(12, 9))));
        Assert.Empty(CoachTaskRules.Evaluate(Student([running], CoachingStatus.Ended), D(12, 9)).Tasks);
    }

    // @BR-f08-dashboard-tien-do-003: việc quá hạn nêu số ngày và phase kế tiếp sớm nhất kèm trạng thái
    [Fact]
    public void BR003_Overdue_task_names_the_earliest_next_phase_and_its_status()
    {
        var running = Running(D(11, 10));
        var scheduled = Scheduled(D(12, 15), "Phase 3");
        var later = Draft(D(1, 12, 2027), "Phase 4");

        var both = CoachTaskRules.Evaluate(Student([running, later, scheduled]), D(12, 9)).Tasks[0];
        Assert.Equal((CoachTaskKind.Overdue, 2, "Phase 3", PhaseStatus.Scheduled), (both.Kind, both.Days!.Value, both.NextPhase!.Name, both.NextPhase.Status));

        var draftOnly = CoachTaskRules.Evaluate(Student([running, Draft(D(12, 15), "Phase 3")]), D(12, 8)).Tasks[0];
        Assert.Equal((1, PhaseStatus.Draft), (draftOnly.Days!.Value, draftOnly.NextPhase!.Status));

        Assert.Null(CoachTaskRules.Evaluate(Student([running]), D(12, 8)).Tasks[0].NextPhase);
    }

    // @BR-f08-dashboard-tien-do-004: phase đang chạy không có phase kế tiếp (kể cả đã quá hạn) → Chưa có phase sau; có Nháp / Đã lên lịch sau → không
    [Fact]
    public void BR004_Running_phase_without_a_next_one_has_no_next()
    {
        var running = Running(D(11, 10));

        Assert.Equal(new[] { CoachTaskKind.NoNext }, Kinds(CoachTaskRules.Evaluate(Student([running]), D(11, 23))));
        Assert.Equal(new[] { CoachTaskKind.Overdue, CoachTaskKind.NoNext }, Kinds(CoachTaskRules.Evaluate(Student([running]), D(12, 9))));
        Assert.Empty(CoachTaskRules.Evaluate(Student([running, Draft(D(12, 8))]), D(11, 23)).Tasks);
        Assert.Empty(CoachTaskRules.Evaluate(Student([running, Scheduled(D(12, 8))]), D(11, 23)).Tasks);
    }

    // @BR-f08-dashboard-tien-do-005: không có phase chạy/Nháp/Đã lên lịch → Chưa có phase sau ("Chưa có phase nào" khi chưa có phase)
    [Fact]
    public void BR005_Student_without_a_running_draft_or_scheduled_phase_has_no_next()
    {
        Assert.Equal(new[] { CoachTaskKind.NoPhase }, Kinds(CoachTaskRules.Evaluate(Student(), Today)));
        Assert.Equal(new[] { CoachTaskKind.NoNext }, Kinds(CoachTaskRules.Evaluate(Student([Ended(D(10, 5), D(11, 1))]), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student([Draft(D(12, 14))]), Today).Tasks);
        Assert.Empty(CoachTaskRules.Evaluate(Student([Scheduled(D(12, 14))]), Today).Tasks);
        Assert.Empty(CoachTaskRules.Evaluate(Student([Ended(D(10, 5), D(11, 1))], CoachingStatus.Ended), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-009
    [Fact]
    public void BR009_Pending_account_is_a_task_until_activated()
    {
        var phases = new[] { Running(D(11, 30)), Scheduled(D(12, 28)) };

        Assert.Equal(new[] { CoachTaskKind.Pending }, Kinds(CoachTaskRules.Evaluate(Student(phases, account: AccountStatus.PendingActivation), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student(phases), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-010: mọi việc theo thứ tự ưu tiên; đã kết thúc coaching → không việc nào
    [Fact]
    public void BR010_Tasks_follow_the_priority_order_and_an_ended_student_has_none()
    {
        var ending = Running(D(11, 14)); // kết thúc 11/12 — còn 4 ngày

        Assert.Equal(new[] { CoachTaskKind.Ending, CoachTaskKind.NoNext, CoachTaskKind.Pending },
            Kinds(CoachTaskRules.Evaluate(Student([ending], account: AccountStatus.PendingActivation), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student([Running(D(11, 2))], CoachingStatus.Ended), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-017: phase hiện tại + vị trí — hôm nay 23/11
    [Fact]
    public void BR017_Position_names_the_week_last_week_start_overdue_pause_or_none()
    {
        var today = D(11, 23);
        PhasePosition Of(StudentSnapshot s) => CoachTaskRules.Evaluate(s, today).Position;

        Assert.Equal(new PhasePosition(PositionKind.Week, 2, 4, D(11, 17), D(11, 23)), Of(Student([Running(D(11, 10))])));
        Assert.Equal(new PhasePosition(PositionKind.LastWeek, 4, 4, Date: D(11, 29)), Of(Student([Running(D(11, 2), name: "Phase 1")])));
        Assert.Equal(new PhasePosition(PositionKind.StartsOn, Date: D(12, 1)), Of(Student([Scheduled(D(12, 1), "Phase 1")])));
        Assert.Equal(new PhasePosition(PositionKind.Overdue, Days: 8), Of(Student([Running(D(10, 19))])));
        Assert.Equal(new PhasePosition(PositionKind.Paused, Date: D(11, 15)),
            Of(Student([Running(D(11, 10))], CoachingStatus.Paused, pausedSince: D(11, 15))));
        Assert.Equal(new PhasePosition(PositionKind.None), Of(Student()));
    }

    // @BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013 dùng lại): phase hiện tại = đang chạy, nếu không thì Nháp/Đã lên lịch sớm nhất
    [Fact]
    public void BR017_Current_phase_is_the_running_one_else_the_earliest_upcoming()
    {
        var running = Running(D(11, 10));
        var draft = Draft(D(12, 8));
        var scheduled = Scheduled(D(12, 1), "Phase 1");

        Assert.Same(running, CoachTaskRules.CurrentPhase([draft, running]));
        Assert.Same(scheduled, CoachTaskRules.CurrentPhase([draft, scheduled]));
        Assert.Null(CoachTaskRules.CurrentPhase([Ended(D(10, 5), D(11, 1))]));
    }
}
