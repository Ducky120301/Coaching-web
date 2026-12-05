using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>
/// Phase của MỘT chương trình ở các trạng thái F06a, dựng bằng method nghiệp vụ (không set trạng thái từ ngoài). Task 4 dùng lại.
/// Phase đủ điều kiện phát hành: một buổi "Push" xếp thứ Hai (Weekday 0) có một bài.
/// </summary>
internal static class PhaseLifecycleFixtures
{
    public static readonly Guid ProgramId = Guid.NewGuid();

    private static readonly Guid CoachId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();
    private static readonly Guid BenchId = Guid.NewGuid();
    private static readonly ExerciseSnapshot Bench = new("Bench press", "Ngực", "Barbell", null);

    public static Phase Draft(string name, DateOnly start, int weeks = 4)
    {
        var phase = Phase.CreateDraft(ProgramId, CoachId, StudentId, new PhaseInfo(name, start, weeks, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", "PUSH", null, null, null, 0,
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])],
            id => id == BenchId ? Bench : null, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>
    /// Phát hành hôm trước ngày bắt đầu → Đã lên lịch (BR-014) với ngày hẹn = start. (Phát hành "vào ngày bắt đầu" khi còn phase chạy bị
    /// từ chối — BR-013, OQ-05 — nên không dựng Đã lên lịch theo cách đó.)
    /// </summary>
    public static Phase Scheduled(string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(name, start, weeks);
        phase.Publish(start.AddDays(-1), programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    /// <summary>Phát hành "vào ngày bắt đầu" khi chương trình chưa có phase chạy → Đang chạy (BR-012) từ start.</summary>
    public static Phase Running(string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(name, start, weeks);
        phase.Publish(start, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }
}

public sealed class PhaseScheduleTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-004: chương trình không có phase chạy, phase Đã lên lịch tới đúng
    // ngày bắt đầu (giờ VN do IClock quyết định — ở đây là tham số today) thì được chọn; trước ngày đó thì không
    [Fact]
    public void BR015_Scheduled_phase_is_next_from_its_start_date()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Null(PhaseSchedule.NextToActivate([phase3], D(12, 7)));
        Assert.Same(phase3, PhaseSchedule.NextToActivate([phase3], D(12, 8)));
        Assert.Same(phase3, PhaseSchedule.NextToActivate([phase3], D(12, 10)));
    }

    // @BR-f06a-phat-hanh-vong-doi-016: có phase Đang chạy thì không phase nào được chọn, kể cả đã quá ngày hẹn
    [Fact]
    public void BR016_Running_phase_blocks_every_scheduled_phase()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Null(PhaseSchedule.NextToActivate([phase2, phase3], D(12, 8)));
        Assert.Null(PhaseSchedule.NextToActivate([phase3, phase2], D(12, 20)));
    }

    // @BR-f06a-phat-hanh-vong-doi-017: nhiều phase đến hạn → chỉ phase hẹn sớm nhất; cùng ngày hẹn → theo Id (ổn định)
    [Fact]
    public void BR017_Only_the_earliest_due_phase_is_next()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(11, 25), weeks: 1);
        var phase4 = PhaseLifecycleFixtures.Scheduled("Phase 4", D(12, 2));

        Assert.Same(phase3, PhaseSchedule.NextToActivate([phase4, phase3], D(12, 4)));

        var a = PhaseLifecycleFixtures.Scheduled("A", D(12, 2));
        var b = PhaseLifecycleFixtures.Scheduled("B", D(12, 2));
        var expected = new[] { a, b }.OrderBy(p => p.Id).First();
        Assert.Same(expected, PhaseSchedule.NextToActivate([b, a], D(12, 4)));
    }

    // @ADR-f06a-phat-hanh-vong-doi-004: phase Nháp không bao giờ tự chạy, dù ngày bắt đầu đã qua
    [Fact]
    public void ADR004_Draft_phase_is_never_next()
    {
        var draft = PhaseLifecycleFixtures.Draft("Nháp", D(11, 2));

        Assert.Null(PhaseSchedule.NextToActivate([draft], D(12, 4)));
        Assert.Null(PhaseSchedule.NextToActivate([], D(12, 4)));
    }

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-001: Scheduled → Running, giữ ngày hẹn khi newStart = StartDate;
    // trả PhaseTransition để ghi lịch sử
    [Fact]
    public void BR015_Activate_moves_a_due_scheduled_phase_to_running()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        var transition = phase3.Activate(D(12, 8), D(12, 8));

        Assert.Equal(PhaseStatus.Running, phase3.Status);
        Assert.Equal(D(12, 8), phase3.StartDate);
        Assert.Equal(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, D(12, 8), null), transition);
    }

    // @ADR-f06a-phat-hanh-vong-doi-004: newStart = hôm nay → ngày bắt đầu dời về hôm nay, ngày kết thúc dự kiến tính lại theo số tuần
    // (4 tuần từ 10/12/2026 → 06/01/2027)
    [Fact]
    public void ADR004_Activate_from_today_moves_the_start_date()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        var transition = phase3.Activate(D(12, 10), D(12, 10));

        Assert.Equal((PhaseStatus.Running, D(12, 10), new DateOnly(2027, 1, 6)), (phase3.Status, phase3.StartDate, phase3.EndDate));
        Assert.Equal(D(12, 10), transition.StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-004: chỉ phase Đã lên lịch đã tới hẹn chuyển được; ngày bắt đầu
    // mới chỉ là hôm nay hoặc ngày hẹn. Lỗi → phase giữ nguyên.
    [Fact]
    public void ADR004_Activate_rejects_wrong_state_early_date_and_other_start()
    {
        var draft = PhaseLifecycleFixtures.Draft("Nháp", D(12, 1));
        Assert.Equal("phase.activate_not_scheduled", ErrorOf(() => draft.Activate(D(12, 4), D(12, 4))));
        Assert.Equal(PhaseStatus.Draft, draft.Status);

        var running = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        Assert.Equal("phase.activate_not_scheduled", ErrorOf(() => running.Activate(D(12, 4), D(12, 4))));

        var early = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        Assert.Equal("phase.activate_not_due", ErrorOf(() => early.Activate(D(12, 7), D(12, 7))));
        Assert.Equal((PhaseStatus.Scheduled, D(12, 8)), (early.Status, early.StartDate));

        Assert.Equal("phase.next_start_invalid", ErrorOf(() => early.Activate(D(12, 10), D(12, 9))));
        Assert.Equal((PhaseStatus.Scheduled, D(12, 8)), (early.Status, early.StartDate));
    }
}
