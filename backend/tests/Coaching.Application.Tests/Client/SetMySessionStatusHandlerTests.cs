using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>F12 Task 8 — PUT status và PUT RIR thực tế / ghi chú theo bài qua SessionLogWriter.</summary>
public sealed class SetMySessionStatusHandlerTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7));

    private readonly ClientFixture _f = new();
    private readonly FakeSessionLogRepository _logs = new();
    private readonly FakeSessionMoveRepository _moves = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private SessionLogWriter Writer(DateOnly today) =>
        new(_f.Reader(today), _f.Phases, _moves, _logs, _f.UnitOfWork, new FakeClock(today));

    private Task<Result<MySessionLogSummaryDto>> StatusAsync(DateOnly today, DateOnly date, string? status) =>
        new SetMySessionStatusHandler(Writer(today)).HandleAsync(date, new SetStatusCommand(status));

    private Task<Result<MySessionLogSummaryDto>> ExerciseAsync(DateOnly today, DateOnly date, string? rir, string? note, int slot = 1) =>
        new SaveMyExerciseNoteHandler(Writer(today)).HandleAsync(date, slot, new SaveExerciseCommand(rir, note));

    private SessionLog StartLog(Phase phase, DateOnly date, DateOnly today, bool withSet = true)
    {
        var content = StudentSchedule.Of(phase, [], today).SessionsOn(date).First().Content;
        var log = SessionLog.Start(_f.Student.Id, phase.Id, date, date, content, At);
        if (withSet)
            log.RecordSet(1, 1, 50m, 8, At);
        _logs.Add(log);
        return log;
    }

    private Phase RunningPhase() => _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

    // ---------- Trạng thái ----------

    // @BR-f12-nhat-ky-checkin-019: Hoàn thành khi chưa có set → 409 session_log.no_sets, không lưu
    [Fact]
    public async Task BR019_Complete_NoSets_409()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30), withSet: false);

        var result = await StatusAsync(D(11, 30), D(11, 30), "Completed");

        Assert.Equal(("session_log.no_sets", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(SessionLogStatus.Draft, log.Status);
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @BR-f12-nhat-ky-checkin-019: buổi Chưa ghi → Hoàn thành cũng 409 và không lưu nhật ký mới
    [Fact]
    public async Task BR019_Complete_NotStarted_NoSets_409_NothingSaved()
    {
        RunningPhase();

        var result = await StatusAsync(D(11, 30), D(11, 30), "Completed");

        Assert.Equal("session_log.no_sets", result.Error!.Code);
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @BR-f12-nhat-ky-checkin-019: có set → Completed, chưa ghi đủ bài vẫn được
    [Fact]
    public async Task BR019_Complete_WithSet_Completed()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));

        var result = await StatusAsync(D(11, 30), D(11, 30), "Completed");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("Completed", result.Value.Status);
        Assert.Equal(SessionLogStatus.Completed, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-020: Bỏ buổi Chưa ghi → nhật ký Skipped không set (khoá chương trình, tạo qua CheckStart)
    [Fact]
    public async Task BR020_Skip_NotStarted_CreatesSkippedLogWithoutSets()
    {
        RunningPhase();

        var result = await StatusAsync(D(11, 30), D(11, 30), "Skipped");

        Assert.True(result.IsSuccess, result.Error?.Code);
        var log = Assert.Single(_logs.Logs);
        Assert.Equal((SessionLogStatus.Skipped, 0), (log.Status, log.Sets.Count));
        Assert.Equal("Skipped", result.Value.Status);
        Assert.Equal(1, _f.Phases.LockCalls);
    }

    // @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-003: phase Tạm dừng + chưa có nhật ký → không bỏ buổi được
    [Fact]
    public async Task BR020_Skip_NotStarted_PausedPhase_409()
    {
        var phase = RunningPhase();
        phase.Pause(D(12, 8));

        var result = await StatusAsync(D(12, 9), D(12, 7), "Skipped");

        Assert.Equal(("training_log.phase_not_running", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_logs.Logs);
    }

    // @BR-f12-nhat-ky-checkin-020: bỏ buổi đã có set → xoá set + RIR, giữ ghi chú
    [Fact]
    public async Task BR020_Skip_ExistingLog_ClearsSetsAndRir_KeepsNote()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));
        log.SetActualRir(1, ActualRir.One, At);
        log.SetNote(1, "đau gối", At);

        var result = await StatusAsync(D(11, 30), D(11, 30), "Skipped");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Empty(log.Sets);
        var exercise = log.ExerciseAt(1);
        Assert.Null(exercise.ActualRir);
        Assert.Equal("đau gối", exercise.Note);
        Assert.Equal(SessionLogStatus.Skipped, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-024: Lưu dở trên buổi Chưa ghi → nhật ký Draft không set
    [Fact]
    public async Task BR024_Draft_NotStarted_CreatesDraftWithoutSets()
    {
        RunningPhase();

        var result = await StatusAsync(D(11, 30), D(11, 30), "Draft");

        Assert.True(result.IsSuccess, result.Error?.Code);
        var log = Assert.Single(_logs.Logs);
        Assert.Equal((SessionLogStatus.Draft, 0), (log.Status, log.Sets.Count));
        Assert.Equal(new MyLogProgressDto(0, 1), result.Value.Progress);
    }

    // @BR-f12-nhat-ky-checkin-024: Lưu dở trên buổi Hoàn thành → Draft, set giữ
    [Fact]
    public async Task BR024_Draft_Completed_KeepsSets()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));
        log.Complete(At);

        var result = await StatusAsync(D(11, 30), D(11, 30), "Draft");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
        Assert.Single(log.Sets);
    }

    // @BR-f12-nhat-ky-checkin-024: mở lại buổi đã bỏ
    [Fact]
    public async Task BR024_Draft_Skipped_ReopensDraft()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30), withSet: false);
        log.Skip(At);

        var result = await StatusAsync(D(11, 30), D(11, 30), "Draft");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // Validator: trạng thái ngoài Draft / Completed / Skipped (kể cả NotStarted) → 400 session_log.status_invalid
    [Theory]
    [InlineData("Done")]
    [InlineData("NotStarted")]
    [InlineData("draft")]
    [InlineData(null)]
    public async Task Status_Invalid_400(string? status)
    {
        RunningPhase();

        var result = await StatusAsync(D(11, 30), D(11, 30), status);

        Assert.Equal((MyTrackingErrors.StatusInvalid.Code, ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_logs.Logs);
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @BR-f12-nhat-ky-checkin-004: phase Tạm dừng / Đã kết thúc không chặn đổi trạng thái và ghi chú của nhật ký đã có
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BR004_PausedOrEndedPhase_ExistingLog_StatusAndNoteStillSucceed(bool ended)
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));
        if (ended)
            phase.End(D(12, 5), "Đạt mục tiêu");
        else
            phase.Pause(D(12, 1));

        var completed = await StatusAsync(D(12, 7), D(11, 30), "Completed");
        var noted = await ExerciseAsync(D(12, 7), D(11, 30), "2", "mệt");

        Assert.True(completed.IsSuccess, completed.Error?.Code);
        Assert.True(noted.IsSuccess, noted.Error?.Code);
        Assert.Equal(SessionLogStatus.Completed, log.Status);
        Assert.Equal(("mệt", ActualRir.Two), (log.ExerciseAt(1).Note, log.ExerciseAt(1).ActualRir));
        Assert.Equal(0, _f.Phases.LockCalls);
    }

    // @ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ (không bản chụp) → 409 not_editable cho cả status, RIR và ghi chú
    [Theory]
    [InlineData("Completed")]
    [InlineData("Skipped")]
    [InlineData("Draft")]
    public async Task ADR001_LegacyF08Log_StatusNotEditable_409(string status)
    {
        var phase = RunningPhase();
        var legacy = SessionLog.Record(_f.Student.Id, phase.Id, D(11, 30), "Push", SessionLogStatus.Draft,
            [new SetEntry(Guid.NewGuid(), "Bench press", 50m, 8)], At);
        _logs.Add(legacy);

        var result = await StatusAsync(D(11, 30), D(11, 30), status);

        Assert.Equal((TrainingLogCodes.NotEditable, ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((SessionLogStatus.Draft, 1), (legacy.Status, legacy.Sets.Count));
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ → RIR / ghi chú cũng 409
    [Fact]
    public async Task ADR001_LegacyF08Log_RirAndNote_NotEditable_409()
    {
        var phase = RunningPhase();
        _logs.Add(SessionLog.Record(_f.Student.Id, phase.Id, D(11, 30), "Push", SessionLogStatus.Draft,
            [new SetEntry(Guid.NewGuid(), "Bench press", 50m, 8)], At));

        var result = await ExerciseAsync(D(11, 30), D(11, 30), "1", "ghi chú");

        Assert.Equal((TrainingLogCodes.NotEditable, ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // ---------- RIR thực tế + ghi chú ----------

    // @BR-f12-nhat-ky-checkin-015: "4+" → FourPlus; volume bài trả về
    [Fact]
    public async Task BR015_FourPlus_Saved()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));

        var result = await ExerciseAsync(D(11, 30), D(11, 30), "4+", null);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(ActualRir.FourPlus, log.ExerciseAt(1).ActualRir);
        Assert.Equal(400m, result.Value.ExerciseVolume);
    }

    // @BR-f12-nhat-ky-checkin-015: RIR để trống xoá giá trị cũ (PUT thay cả hai)
    [Fact]
    public async Task BR015_NullRir_ClearsPrevious()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));
        log.SetActualRir(1, ActualRir.Two, At);

        var result = await ExerciseAsync(D(11, 30), D(11, 30), null, "ok");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Null(log.ExerciseAt(1).ActualRir);
        Assert.Equal("ok", log.ExerciseAt(1).Note);
    }

    // @BR-f12-nhat-ky-checkin-015: "5" → 400 exercise_log.rir_invalid, không lưu
    [Fact]
    public async Task BR015_Five_RirInvalid_400()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));

        var result = await ExerciseAsync(D(11, 30), D(11, 30), "5", null);

        Assert.Equal(("exercise_log.rir_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Null(log.ExerciseAt(1).ActualRir);
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // @BR-f12-nhat-ky-checkin-016: ghi chú 501 ký tự → 400; 500 ký tự lưu được
    [Fact]
    public async Task BR016_Note_501_TooLong_500_Ok()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30));

        var tooLong = await ExerciseAsync(D(11, 30), D(11, 30), null, new string('a', 501));
        var ok = await ExerciseAsync(D(11, 30), D(11, 30), null, new string('a', 500));

        Assert.Equal(("exercise_log.note_too_long", ErrorKind.Validation), (tooLong.Error!.Code, tooLong.Error.Kind));
        Assert.True(ok.IsSuccess, ok.Error?.Code);
        Assert.Equal(500, log.ExerciseAt(1).Note!.Length);
    }

    // @BR-f12-nhat-ky-checkin-016: slot ngoài buổi → 404 exercise_not_found
    [Fact]
    public async Task BR016_UnknownSlot_404()
    {
        var phase = RunningPhase();
        StartLog(phase, D(11, 30), D(11, 30));

        var result = await ExerciseAsync(D(11, 30), D(11, 30), "1", null, slot: 9);

        Assert.Equal(("training_log.exercise_not_found", ErrorKind.NotFound), (result.Error!.Code, result.Error.Kind));
    }

    // Quyết định: spec không cấm RIR trên buổi Bỏ buổi (BR-020 chỉ nói xoá RIR lúc bỏ) → theo hành vi Domain: ghi được, buổi vẫn Bỏ buổi
    [Fact]
    public async Task BR020_ActualRirOnSkippedLog_FollowsDomain_Saved_StatusStaysSkipped()
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30), D(11, 30), withSet: false);
        log.Skip(At);

        var result = await ExerciseAsync(D(11, 30), D(11, 30), "1", "đau gối");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Skipped", ActualRir.One, "đau gối"), (result.Value.Status, log.ExerciseAt(1).ActualRir, log.ExerciseAt(1).Note));
    }
}
