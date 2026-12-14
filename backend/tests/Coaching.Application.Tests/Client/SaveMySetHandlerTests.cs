using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>F12 Task 7 — PUT / DELETE một set qua SessionLogWriter (@ADR-f12-nhat-ky-checkin-002 @ADR-f12-nhat-ky-checkin-003).</summary>
public sealed class SaveMySetHandlerTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7));

    private readonly ClientFixture _f = new();
    private readonly FakeSessionLogRepository _logs = new();
    private readonly FakeSessionMoveRepository _moves = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private SessionLogWriter Writer(DateOnly today) =>
        new(_f.Reader(today), _f.Phases, _moves, _logs, _f.UnitOfWork, new FakeClock(today));

    private Task<Result<MySessionLogSummaryDto>> SaveAsync(DateOnly today, DateOnly date, int setNumber, decimal? kg, int? reps, int slot = 1) =>
        new SaveMySetHandler(Writer(today)).HandleAsync(date, slot, setNumber, new SaveSetCommand(kg, reps));

    private SessionLog StartLog(Phase phase, DateOnly date, DateOnly today)
    {
        var content = StudentSchedule.Of(phase, [], today).SessionsOn(date).First().Content;
        var log = SessionLog.Start(_f.Student.Id, phase.Id, date, date, content, At);
        log.RecordSet(1, 1, 50m, 8, At);
        _logs.Add(log);
        return log;
    }

    // @ADR-f12-nhat-ky-checkin-003: chưa có nhật ký → khoá chương trình một lần rồi tạo log + lưu set
    [Fact]
    public async Task ADR003_NoLog_LocksProgramThenStarts()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await SaveAsync(D(11, 30), D(11, 30), 1, 26m, 9);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(1, _f.Phases.LockCalls);
        var log = Assert.Single(_logs.Logs);
        Assert.Single(log.Sets);
        Assert.Equal(("Draft", new MyLogProgressDto(1, 1)), (result.Value.Status, result.Value.Progress));
        Assert.Equal(26m * 9, result.Value.ExerciseVolume);
    }

    // @ADR-f12-nhat-ky-checkin-003: đã có nhật ký → đi đường sửa, không khoá chương trình
    [Fact]
    public async Task ADR003_ExistingLog_NoProgramLock()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(11, 30));

        var result = await SaveAsync(D(11, 30), D(11, 30), 1, 60m, 10);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(0, _f.Phases.LockCalls);
        Assert.Equal(60m, Assert.Single(Assert.Single(_logs.Logs).Sets).Kg);
    }

    // @BR-f12-nhat-ky-checkin-011: cùng một set lưu hai lần → một dòng, lần sau thắng
    [Fact]
    public async Task BR011_SameSetTwice_LastWins()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        await SaveAsync(D(11, 30), D(11, 30), 3, 26m, 9);
        var second = await SaveAsync(D(11, 30), D(11, 30), 3, 26m, 8);

        Assert.True(second.IsSuccess, second.Error?.Code);
        var set = Assert.Single(Assert.Single(_logs.Logs).Sets);
        Assert.Equal((3, 8), (set.SetNumber, set.Reps));
    }

    // @BR-f12-nhat-ky-checkin-003: phase Tạm dừng, chưa có nhật ký → 409, không tạo
    [Fact]
    public async Task BR003_PausedPhase_NoLog_409()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        phase.Pause(D(12, 8));

        var result = await SaveAsync(D(12, 9), D(12, 7), 1, 26m, 9);

        Assert.False(result.IsSuccess);
        Assert.Equal(("training_log.phase_not_running", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_logs.Logs);
    }

    // @BR-f12-nhat-ky-checkin-002: ngày mai → 400
    [Fact]
    public async Task BR002_Future_400()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await SaveAsync(D(11, 30), D(12, 7), 1, 26m, 9);

        Assert.Equal(("training_log.future_day", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_logs.Logs);
    }

    // set_log.reps_required: Reps null → 400 và không tạo nhật ký (domain từ chối trước khi lưu)
    [Fact]
    public async Task BR010_RepsNull_RepsRequired_400()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await SaveAsync(D(11, 30), D(11, 30), 1, 26m, null);

        Assert.Equal(("set_log.reps_required", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @BR-f12-nhat-ky-checkin-004: Phase Tạm dừng hoặc Đã kết thúc không chặn sửa nhật ký đã có (ví dụ ✅ của spec)
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BR004_PausedOrEndedPhase_ExistingLog_SaveSetStillSucceeds(bool ended)
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(11, 30));
        if (ended)
            phase.End(D(12, 5), "Đạt mục tiêu");
        else
            phase.Pause(D(12, 1));

        var result = await SaveAsync(D(12, 7), D(11, 30), 1, 28m, 10);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var set = Assert.Single(Assert.Single(_logs.Logs).Sets);
        Assert.Equal((28m, 10), (set.Kg, set.Reps));
        Assert.Equal(0, _f.Phases.LockCalls);
    }

    // @ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ (không có bản chụp bài) không sửa được → 409 not_editable, không ghi set
    [Fact]
    public async Task ADR001_LegacyF08Log_NotEditable_409_NoSetWritten()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        var legacy = SessionLog.Record(_f.Student.Id, phase.Id, D(11, 30), "Push", SessionLogStatus.Draft,
            [new SetEntry(Guid.NewGuid(), "Bench press", 50m, 8)], At);
        _logs.Add(legacy);

        var result = await SaveAsync(D(11, 30), D(11, 30), 2, 60m, 10);

        Assert.Equal((TrainingLogCodes.NotEditable, ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Single(legacy.Sets);
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @BR-f12-nhat-ky-checkin-013: xoá set → tiến độ cập nhật
    [Fact]
    public async Task BR013_DeleteSet_ProgressUpdated()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(11, 30));

        var result = await new DeleteMySetHandler(Writer(D(11, 30))).HandleAsync(D(11, 30), 1, 1);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(new MyLogProgressDto(0, 1), result.Value.Progress);
        Assert.Empty(Assert.Single(_logs.Logs).Sets);
    }
    // NFR-f12-nhat-ky-checkin-004: máy kia vừa tạo nhật ký (set 2) → lần lưu đầu va unique → chạy lại đi đường sửa: một nhật ký, giữ cả hai set
    [Fact]
    public async Task NFR004_UniqueCollision_RetriesOnEditPath_KeepsBothSets()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        var unitOfWork = new CollidingUnitOfWork
        {
            OnCollision = () =>
            {
                _logs.Logs.Clear(); // bản của lệnh này bị rollback
                var other = SessionLog.Start(_f.Student.Id, phase.Id, D(11, 30), D(11, 30),
                    StudentSchedule.Of(phase, [], D(11, 30)).SessionsOn(D(11, 30)).First().Content, At);
                other.RecordSet(1, 2, 26m, 8, At);
                _logs.Add(other);
            },
        };
        var writer = new SessionLogWriter(_f.Reader(D(11, 30)), _f.Phases, _moves, _logs, unitOfWork, new FakeClock(D(11, 30)));

        var result = await new SaveMySetHandler(writer).HandleAsync(D(11, 30), 1, 1, new SaveSetCommand(26m, 9));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((2, 1), (unitOfWork.Attempts, unitOfWork.SaveCount));
        var log = Assert.Single(_logs.Logs);
        Assert.Equal(new (int?, int?)[] { (1, 9), (2, 8) }, log.Sets.OrderBy(x => x.SetNumber).Select(x => (x.SetNumber, x.Reps)).ToArray());
    }

    // NFR-f12-nhat-ky-checkin-004: chỉ chạy lại một lần — va lần hai thì ném ra (API trả 409 chung)
    [Fact]
    public async Task NFR004_SecondCollision_Propagates()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        var unitOfWork = new CollidingUnitOfWork { Collisions = 2, OnCollision = _logs.Logs.Clear };
        var writer = new SessionLogWriter(_f.Reader(D(11, 30)), _f.Phases, _moves, _logs, unitOfWork, new FakeClock(D(11, 30)));

        await Assert.ThrowsAsync<UniqueConstraintException>(() =>
            new SaveMySetHandler(writer).HandleAsync(D(11, 30), 1, 1, new SaveSetCommand(26m, 9)));
        Assert.Equal(2, unitOfWork.Attempts);
    }
}
