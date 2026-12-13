using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F06a Task 5 — thu hồi (BR-028) và sửa theo trạng thái (BR-030, 032, 033) ở aggregate Phase.</summary>
public sealed class PhaseEditLockTests
{
    /// <summary>Thứ Sáu 04/12/2026 — "hôm nay" của living doc.</summary>
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly Guid Bench = Guid.NewGuid();
    private static readonly Guid Squat = Guid.NewGuid();

    private static ExerciseSnapshot? Library(Guid id) =>
        id == Bench ? new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null)
        : id == Squat ? new ExerciseSnapshot("Back squat", "Đùi trước", "Barbell", null)
        : null;

    private static SessionDraft Session(string name, int weekday, Guid exercise) =>
        new(null, name, null, null, null, null, weekday, [new SessionExerciseDraft(null, exercise, null, null, null, null, null, null)]);

    /// <summary>Phase nháp đủ buổi (Push Thứ Hai, Legs Thứ Tư), bắt đầu <paramref name="start"/>, 4 tuần.</summary>
    private static Phase Ready(DateOnly start)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("Phase 3", start, 4, 2, "Giữ nhịp giảm 0,2–0,3 kg/tuần.", null));
        phase.ReplaceSessions([Session("Push", 0, Bench), Session("Legs", 2, Squat)], Library, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>Đã lên lịch 08/12/2026 (phát hành 04/12, chương trình không có phase chạy).</summary>
    private static Phase Scheduled()
    {
        var phase = Ready(new DateOnly(2026, 12, 8));
        phase.Publish(Today, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    /// <summary>Đang chạy từ 10/11/2026 (phát hành 04/12, chương trình không có phase chạy — BR-012).</summary>
    private static Phase Running()
    {
        var phase = Ready(new DateOnly(2026, 11, 10));
        phase.Publish(Today, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }

    private static Phase Ended()
    {
        var phase = Running();
        phase.End(Today, "Hoàn thành phase");
        Assert.Equal(PhaseStatus.Ended, phase.Status);
        return phase;
    }

    private static Phase InState(string state) => state switch
    {
        "Running" => Running(),
        "Ended" => Ended(),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>Chữ ký nội dung: thông tin + buổi + bài (để so "không đổi").</summary>
    private static string Content(Phase p) =>
        $"{p.Name}|{p.StartDate}|{p.Weeks}|{p.SessionsPerWeek}|{p.Goal}|{p.ScheduleNote}|" + string.Join(";", p.Sessions.Select(s =>
            $"{s.Name}@{s.Weekday}:" + string.Join(",", s.Exercises.OrderBy(e => e.Position).Select(e => $"{e.Snapshot.Name}x{e.Dose.Sets}"))));

    private static DomainException Rejected(Action action) => Assert.Throws<DomainException>(action);

    // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-001: thu hồi phase Đã lên lịch → Nháp, giữ ngày bắt đầu và nội dung
    [Fact]
    public void BR028_Unschedule_returns_a_scheduled_phase_to_draft_keeping_start_and_content()
    {
        var phase = Scheduled();
        var before = Content(phase);

        var transition = phase.Unschedule();

        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
        Assert.Equal(before, Content(phase));
        Assert.Null(phase.EndedOn);
        Assert.Equal(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Draft, new DateOnly(2026, 12, 8), null), transition);
    }

    // @BR-f06a-phat-hanh-vong-doi-028: chỉ phase Đã lên lịch thu hồi được — Nháp, Đang chạy, Kết thúc bị từ chối, phase giữ nguyên
    [Theory]
    [InlineData("Draft")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public void BR028_Only_a_scheduled_phase_can_be_unscheduled(string state)
    {
        var phase = state == "Draft" ? Ready(new DateOnly(2026, 12, 8)) : InState(state);
        var status = phase.Status;

        var error = Rejected(() => phase.Unschedule());

        Assert.Equal(("phase.unschedule_not_scheduled", "Chỉ thu hồi được phase đã lên lịch."), (error.Code, error.Message));
        Assert.Equal(status, phase.Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-030: nội dung phase Đã lên lịch sửa được như phase Nháp (đổi bài, đổi thông tin) và vẫn Đã lên lịch
    [Fact]
    public void BR030_A_scheduled_phase_can_be_edited_like_a_draft()
    {
        var phase = Scheduled();
        var push = phase.Sessions.Single(s => s.Name == "Push");

        phase.ReplaceSessions(
            [new SessionDraft(push.Id, "Push", null, null, null, null, 0,
                [new SessionExerciseDraft(null, Squat, 4, null, null, null, null, null)]),
             Session("Legs", 2, Squat)],
            Library, _ => PlanDose.Default);
        phase.UpdateInfo(new PhaseInfo("Phase 3 sửa", phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, null));
        phase.SetCheckInMetrics(CheckInMetric.None);

        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        Assert.Equal("Phase 3 sửa", phase.Name);
        Assert.Equal("Back squat", Assert.Single(phase.Sessions.Single(s => s.Name == "Push").Exercises).Snapshot.Name);
    }

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: mọi mutator của phase Đang chạy / Kết thúc ném phase.not_editable
    // và phase giữ nguyên (EnsureEditable là lệnh đầu tiên — không có đường sửa lén)
    [Theory]
    [InlineData("Running", "Phase đang chạy chỉ xem được, chưa sửa được.")]
    [InlineData("Ended", "Phase đã kết thúc, không sửa được.")]
    public void BR032_BR033_Running_and_ended_phases_reject_every_change(string state, string message)
    {
        var phase = InState(state);
        var before = Content(phase);
        var (targets, metrics, supplements) = (phase.Targets, phase.CheckInMetrics, phase.Supplements.Count);
        var push = phase.Sessions.Single(s => s.Name == "Push");
        Action[] changes =
        [
            () => phase.UpdateInfo(new PhaseInfo("Phase 2 sửa", phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, null)),
            () => phase.UpdateInfo(new PhaseInfo(phase.Name, new DateOnly(2026, 11, 17), phase.Weeks, phase.SessionsPerWeek, phase.Goal, null)),
            () => phase.ReplaceSessions(
                [new SessionDraft(push.Id, "Push", null, null, null, null, 0,
                    [new SessionExerciseDraft(push.Exercises.Single().Id, Bench, 5, null, null, null, null, null)]),
                 Session("Legs", 2, Squat)],
                Library, _ => PlanDose.Default),
            () => phase.ReplaceSessions([]),
            () => phase.ReplaceMenu([], _ => null),
            () => phase.PinOriginalMenu(),
            () => phase.ReplaceSupplements([new SupplementDraft("Creatine", "5 gram", "PreWorkout", null)]),
            () => phase.SetTargets(ActivityTargets.Empty),
            () => phase.SetCheckInMetrics(CheckInMetric.None),
        ];

        foreach (var change in changes)
        {
            var error = Rejected(change);
            Assert.Equal(("phase.not_editable", message), (error.Code, error.Message));
        }

        Assert.Equal(before, Content(phase));
        Assert.Equal((targets, metrics, supplements), (phase.Targets, phase.CheckInMetrics, phase.Supplements.Count));
    }

    // @BR-f06a-phat-hanh-vong-doi-033: nhân bản phase đã Kết thúc vẫn được — bản mới là Nháp, nguồn không đổi
    [Fact]
    public void BR033_An_ended_phase_can_still_be_cloned()
    {
        var phase = Ended();
        var before = Content(phase);

        var clone = phase.CloneTo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 12, 8));

        Assert.Equal(PhaseStatus.Draft, clone.Status);
        Assert.Equal((PhaseStatus.Ended, before), (phase.Status, Content(phase)));
    }
}
