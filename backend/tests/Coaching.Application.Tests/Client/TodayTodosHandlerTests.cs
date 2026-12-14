using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>F12 Task 10 — việc còn thiếu, bước chân hôm nay (GET /me/today) và trạng thái tập theo ngày (GET /me/phases/{id}/weeks/{n}).</summary>
public sealed class TodayTodosHandlerTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7));
    private static readonly Guid BenchId = Guid.NewGuid();
    private static readonly Guid SquatId = Guid.NewGuid();

    private readonly ClientFixture _f = new();
    private readonly FakeSessionLogRepository _logs = new();
    private readonly FakeCheckInRepository _checkIns = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private GetMyTodayHandler Today(DateOnly today) => new(_f.Reader(today), _checkIns, _logs);

    private async Task<MyTodayDto> TodayAsync(DateOnly today)
    {
        var result = await Today(today).HandleAsync();
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    private Phase RunningPush(int exercises = 1, ActivityTarget? steps = null)
    {
        var begin = D(11, 30);
        var phase = Phase.CreateDraft(_f.Program.Id, _f.CoachId, _f.Student.Id, new PhaseInfo("Phase 1", begin, 4, 1, null, null));
        var items = new[] { BenchId, SquatId }.Take(exercises)
            .Select(id => new SessionExerciseDraft(null, id, 3, "8-10", null, null, null, null)).ToList();
        phase.ReplaceSessions([new SessionDraft(null, "Push", "PUSH", null, null, null, 0, items)],
            id => new ExerciseSnapshot(id == BenchId ? "Bench press" : "Squat", "Ngực", "Barbell", null), _ => PlanDose.Default);
        if (steps is not null)
            phase.SetTargets(ActivityTargets.Empty with { Steps = steps });
        phase.Publish(begin, programHasRunning: false, startToday: false);
        return _f.Add(phase);
    }

    private SessionLog AddLog(Phase phase, DateOnly date, params int[] slotsWithSets)
    {
        var content = StudentSchedule.Of(phase, [], date).SessionsOn(date).First().Content;
        var log = SessionLog.Start(_f.Student.Id, phase.Id, date, date, content, At);
        foreach (var slot in slotsWithSets)
            log.RecordSet(slot, 1, 60m, 10, At);
        _logs.Add(log);
        _f.Tracking.Logs.Add(log);
        return log;
    }

    private void AddCheckIn(DateOnly date, CheckInValues values) => _checkIns.Add(CheckIn.Record(_f.Student.Id, date, values, At));

    private static CheckInValues Steps(int steps) => new(null, steps, null, null, null, null);

    // @BR-f12-nhat-ky-checkin-040: buổi hôm nay chưa có nhật ký -> việc "Chưa ghi" với 0 / số bài của buổi
    [Fact]
    public async Task BR040_TodayPushNotStarted_LogTodo()
    {
        RunningPush(exercises: 2);

        var today = await TodayAsync(D(11, 30));

        Assert.Equal(new MyLogTodoDto("Push", D(11, 30), "NotStarted", 0, 2), today.Todos.Log);
    }

    // @BR-f12-nhat-ky-checkin-040: nhật ký Lưu dở (1 trong 2 bài có set) -> "Lưu dở" kèm tiến độ ghi
    [Fact]
    public async Task BR040_TodayDraft_LogTodoWithProgress()
    {
        var phase = RunningPush(exercises: 2);
        AddLog(phase, D(11, 30), 1);

        var today = await TodayAsync(D(11, 30));

        Assert.Equal(new MyLogTodoDto("Push", D(11, 30), "Draft", 1, 2), today.Todos.Log);
    }

    // @BR-f12-nhat-ky-checkin-040: Hoàn thành / Bỏ buổi -> không còn việc nhật ký
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BR040_CompletedOrSkipped_NoLogTodo(bool skipped)
    {
        var phase = RunningPush();
        var log = skipped ? AddLog(phase, D(11, 30)) : AddLog(phase, D(11, 30), 1);
        if (skipped)
            log.Skip(At);
        else
            log.Complete(At);

        var today = await TodayAsync(D(11, 30));

        Assert.Null(today.Todos.Log);
        Assert.Equal(skipped ? "Skipped" : "Completed", today.Session!.LogStatus);
    }

    // @BR-f12-nhat-ky-checkin-040: ngày nghỉ (không có buổi) -> không có việc nhật ký
    [Fact]
    public async Task BR040_RestDay_NoLogTodo()
    {
        RunningPush();

        var today = await TodayAsync(D(12, 1));

        Assert.Null(today.Session);
        Assert.Null(today.Todos.Log);
    }

    // @BR-f12-nhat-ky-checkin-041: chưa check-in hôm nay -> còn việc check-in (check-in hôm qua không tính)
    [Fact]
    public async Task BR041_NoCheckInToday_CheckInTodo()
    {
        RunningPush();
        AddCheckIn(D(11, 29), Steps(1000));

        var today = await TodayAsync(D(11, 30));

        Assert.True(today.Todos.CheckIn);
    }

    // @BR-f12-nhat-ky-checkin-041: check-in một phần (chỉ cân nặng) cũng coi là đã check-in
    [Fact]
    public async Task BR041_PartialCheckIn_NoTodo()
    {
        RunningPush();
        AddCheckIn(D(11, 30), new CheckInValues(72.4m, null, null, null, null, null));

        var today = await TodayAsync(D(11, 30));

        Assert.False(today.Todos.CheckIn);
    }

    // @BR-f12-nhat-ky-checkin-041: chưa có phase vẫn có việc check-in, không có việc nhật ký
    [Fact]
    public async Task BR041_NoPhase_StillCheckInTodo()
    {
        var today = await TodayAsync(D(11, 30));

        Assert.Null(today.Phase);
        Assert.True(today.Todos.CheckIn);
        Assert.Null(today.Todos.Log);
        Assert.Equal(new MyStepsDto(0, null, null, null), today.Steps);
    }

    // @BR-f12-nhat-ky-checkin-042: 3150 / tối thiểu 8000 -> còn 4850, đạt 39%
    [Fact]
    public async Task BR042_Steps_BelowMinimum()
    {
        RunningPush(steps: new ActivityTarget(TargetKind.Range, 8000m, 10000m));
        AddCheckIn(D(11, 30), Steps(3150));

        var today = await TodayAsync(D(11, 30));

        Assert.Equal(new MyStepsDto(3150, 8000m, 4850m, 39), today.Steps);
    }

    // @BR-f12-nhat-ky-checkin-042: đạt / vượt chỉ tiêu -> còn 0, đạt 100%
    [Fact]
    public async Task BR042_Steps_AtOrAboveMinimum_CappedAt100()
    {
        RunningPush(steps: new ActivityTarget(TargetKind.Range, 8000m, 10000m));
        AddCheckIn(D(11, 30), Steps(9000));

        var today = await TodayAsync(D(11, 30));

        Assert.Equal(new MyStepsDto(9000, 8000m, 0m, 100), today.Steps);
    }

    // @BR-f12-nhat-ky-checkin-042: chưa check-in -> 0 bước, còn đủ chỉ tiêu
    [Fact]
    public async Task BR042_Steps_NoCheckIn_Zero()
    {
        RunningPush(steps: new ActivityTarget(TargetKind.Range, 8000m, 10000m));

        var today = await TodayAsync(D(11, 30));

        Assert.Equal(new MyStepsDto(0, 8000m, 8000m, 0), today.Steps);
    }

    // @BR-f12-nhat-ky-checkin-042: phase không có chỉ tiêu bước -> chỉ có số bước hôm nay
    [Fact]
    public async Task BR042_Steps_NoTarget_OnlyToday()
    {
        RunningPush();
        AddCheckIn(D(11, 30), Steps(5000));

        var today = await TodayAsync(D(11, 30));

        Assert.Equal(new MyStepsDto(5000, null, null, null), today.Steps);
    }

    // @BR-f12-nhat-ky-checkin-043: mỗi buổi của lịch tuần và mỗi ngày của dải tuần kèm trạng thái nhật ký (Hoàn thành / Lưu dở / Bỏ buổi / chưa có)
    [Fact]
    public async Task BR043_WeekDaysLogStatus()
    {
        var phase = Phase.CreateDraft(_f.Program.Id, _f.CoachId, _f.Student.Id, new PhaseInfo("Phase 1", D(11, 16), 4, 4, null, null));
        phase.ReplaceSessions(
            Enumerable.Range(0, 4).Select(i => new SessionDraft(null, $"Buổi {i}", "PUSH", null, null, null, new[] { 0, 1, 3, 5 }[i],
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])).ToList(),
            _ => new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null), _ => PlanDose.Default);
        phase.Publish(D(11, 16), programHasRunning: false, startToday: false);
        _f.Add(phase);
        AddLog(phase, D(11, 16), 1).Complete(At);
        AddLog(phase, D(11, 17), 1);
        AddLog(phase, D(11, 19)).Skip(At);

        var week = await new GetMyWeekHandler(_f.Reader(D(11, 18))).HandleAsync(phase.Id, 1);

        Assert.True(week.IsSuccess, week.Error?.Code);
        Assert.Equal(
            new string?[] { "Completed", "Draft", "Skipped", null },
            week.Value.Days.SelectMany(d => d.Sessions).Select(s => s.LogStatus));

        var today = await TodayAsync(D(11, 18));
        Assert.Equal(
            new string?[] { "Completed", "Draft", null, "Skipped", null, null, null },
            today.Week!.Days.Select(d => d.LogStatus));
    }
}
