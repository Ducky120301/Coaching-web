using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Client;

/// <summary>F11 Task 5 — GET /api/client/me/phases/{id}/weeks/{n}: các ngày của tuần, buổi theo ngày, ngày dời hợp lệ (@ADR-f11-hom-nay-lich-dinh-duong-005).</summary>
public sealed class GetMyWeekHandlerTests
{
    private readonly ClientFixture _f = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private Task<Result<MyWeekDto>> WeekAsync(Guid phaseId, int week, DateOnly today) =>
        new GetMyWeekHandler(_f.Reader(today)).HandleAsync(phaseId, week);

    // @ADR-f11-hom-nay-lich-dinh-duong-005: tuần 1 từ 30/11 — 7 ngày, buổi Push thứ Hai đủ bài + liều, dời được sang 6 ngày còn lại của tuần
    [Fact]
    public async Task ADR005_Week_lists_days_sessions_and_move_targets()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await WeekAsync(phase.Id, 1, D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var week = result.Value;
        Assert.Equal(("Phase 1", 1, D(11, 30), D(12, 6), 7), (week.Phase.Name, week.Number, week.Start, week.End, week.Days.Count));
        var push = Assert.Single(week.Days[0].Sessions);
        Assert.Equal(("Push", true), (push.Name, week.Days[0].IsToday));
        var exercise = Assert.Single(push.Exercises);
        Assert.Equal(("Bench press", 3, "8-10", "1-2", "8-9", 120), (exercise.Name, exercise.Sets, exercise.Reps, exercise.Rir, exercise.Rpe, exercise.RestSeconds));
        Assert.True(push.CanMove);
        Assert.Equal(Enumerable.Range(1, 6).Select(i => D(11, 30).AddDays(i)), push.MoveTargets);
        Assert.All(week.Days.Skip(1), d => Assert.Empty(d.Sessions));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-007 @BR-f11-hom-nay-lich-dinh-duong-007: WeekStarts theo PhaseTimeline — phase tạm dừng từ 04/12, hôm nay 07/12 → tuần 2 lùi 3 ngày
    [Fact]
    public async Task ADR007_Week_starts_shift_by_paused_days()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        phase.Pause(D(12, 4));

        var starts = (await WeekAsync(phase.Id, 1, D(12, 7))).Value.Phase.WeekStarts;

        Assert.Equal(4, starts.Count);
        Assert.Equal(D(11, 30), starts[0]);
        Assert.Equal(D(12, 10), starts[1]);
        Assert.Equal(D(12, 17), starts[2]);
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching vẫn xem lịch nhưng không có ngày dời
    [Fact]
    public async Task ADR005_Ended_coaching_has_no_move_targets()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        PlanFakes.WithCoaching(_f.Student, CoachingStatus.Ended);

        var push = Assert.Single((await WeekAsync(phase.Id, 1, D(11, 30))).Value.Days[0].Sessions);

        Assert.False(push.CanMove);
        Assert.Empty(push.MoveTargets);
    }

    // tech-design §3: tuần ngoài 1…số tuần → 400 plan.week_invalid
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task ADR007_Week_outside_the_phase_is_invalid(int week)
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await WeekAsync(phase.Id, week, D(11, 30));

        Assert.Equal(("plan.week_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-002 @BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp, Đã lên lịch, của học viên khác
    // → 404 phase.not_found
    [Fact]
    public async Task NFR001_Draft_scheduled_and_other_students_phases_are_not_found()
    {
        var draft = _f.Add(LifecyclePhases.Draft(_f.Program, "Phase 2", D(12, 28)));
        var scheduled = _f.Add(LifecyclePhases.Scheduled(_f.Program, "Phase 3", D(12, 28)));
        var other = PlanFakes.Student(_f.CoachId, "Hoàng Minh Đức");
        _f.Students.Students.Add(other);
        var othersPhase = _f.Add(LifecyclePhases.Running(Program.Create(_f.CoachId, other.Id), "Phase 1", D(11, 30)));

        foreach (var id in new[] { draft.Id, scheduled.Id, othersPhase.Id })
        {
            var result = await WeekAsync(id, 1, D(11, 30));
            Assert.Equal(("phase.not_found", ErrorKind.NotFound), (result.Error!.Code, result.Error.Kind));
        }
    }
}
