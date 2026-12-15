using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>F12 Task 6 — GET /api/client/me/session-logs/{date} (@ADR-f12-nhat-ky-checkin-004 @ADR-f12-nhat-ky-checkin-008).</summary>
public sealed class GetMySessionLogHandlerTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7));

    private readonly ClientFixture _f = new();
    private readonly FakeSessionLogRepository _logs = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private Task<Result<MySessionLogDto>> GetAsync(DateOnly today, DateOnly date) =>
        new GetMySessionLogHandler(_f.Reader(today), _logs).HandleAsync(date);

    private static SessionContent ContentOn(Phase phase, DateOnly today, DateOnly date) =>
        StudentSchedule.Of(phase, [], today).SessionsOn(date).First().Content;

    private SessionLog StartLog(Phase phase, DateOnly date, DateOnly today, params (int Slot, int Number, decimal? Kg, int Reps)[] sets)
    {
        var log = SessionLog.Start(_f.Student.Id, phase.Id, date, date, ContentOn(phase, today, date), At);
        foreach (var s in sets)
            log.RecordSet(s.Slot, s.Number, s.Kg, s.Reps, At);
        _logs.Add(log);
        return log;
    }

    // @ADR-f12-nhat-ky-checkin-004: chưa có nhật ký → xem trước buổi dự kiến (Slot 1…n), sửa được
    [Fact]
    public async Task ADR004_NotStarted_PreviewFromSession()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await GetAsync(D(11, 30), D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var dto = result.Value;
        Assert.Equal(("NotStarted", "Push", true, (string?)null, (int?)1), (dto.Status, dto.SessionName, dto.CanEdit, dto.BlockedCode, dto.WeekNumber));
        Assert.Equal(new MyLogProgressDto(0, 1), dto.Progress);
        Assert.Null(dto.SavedAt);
        var exercise = Assert.Single(dto.Exercises);
        Assert.Equal((1, "Bench press", 3, "8-10"), (exercise.Slot, exercise.Name, exercise.PlannedSets, exercise.PlannedReps));
        Assert.Empty(exercise.Sets);
        Assert.Equal(0m, exercise.Volume);
    }

    // @BR-f12-nhat-ky-checkin-007: có nhật ký → bài từ bản chụp của log, không phải nội dung phase hiện tại
    [Fact]
    public async Task BR007_ExistingLog_UsesSnapshot()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(11, 30), (1, 1, 60m, 10));
        // phase đổi sau khi nhật ký tạo: bản mới (hiệu lực 07/12) bỏ hết buổi
        phase.CreateVersion(phase.CaptureContent() with { Sessions = [] }, D(12, 7), "Đổi", D(12, 1), Guid.NewGuid(), At);

        var result = await GetAsync(D(12, 1), D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Draft", "Bench press"), (result.Value.Status, Assert.Single(result.Value.Exercises).Name));
        Assert.Equal(new MyLogSetDto(1, 60m, 10), Assert.Single(result.Value.Exercises[0].Sets));
        Assert.Equal(At, result.Value.SavedAt);
    }

    // @BR-f12-nhat-ky-checkin-025: lần trước của bài = ngày gần nhất trước ngày xem có set của bài
    [Fact]
    public async Task BR025_PreviousPerExercise()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(12, 7), (1, 1, 50m, 8), (1, 2, 55m, 6));

        var result = await GetAsync(D(12, 7), D(12, 7));

        var previous = Assert.Single(result.Value.Exercises).Previous!;
        Assert.Equal(D(11, 30), previous.Date);
        Assert.Equal([new MyPreviousSetDto(50m, 8), new MyPreviousSetDto(55m, 6)], previous.Sets);
        var first = await GetAsync(D(12, 7), D(11, 30));
        Assert.Null(first.Value.Exercises[0].Previous); // chưa có buổi nào trước ngày 30/11
    }

    // @BR-f12-nhat-ky-checkin-026: Volume = tổng kg × reps
    [Fact]
    public async Task BR026_VolumePerExercise()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(11, 30), (1, 1, 50m, 8), (1, 2, 55m, 6));

        var result = await GetAsync(D(11, 30), D(11, 30));

        Assert.Equal((50m * 8) + (55m * 6), result.Value.Exercises[0].Volume);
        Assert.Equal(new MyLogProgressDto(1, 1), result.Value.Progress);
    }

    // @BR-f12-nhat-ky-checkin-003: phase Tạm dừng (từ 08/12), ngày 07/12 chưa có nhật ký → xem được nhưng không ghi mới
    [Fact]
    public async Task BR003_PausedPhase_NewLogBlocked()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        phase.Pause(D(12, 8));

        var result = await GetAsync(D(12, 9), D(12, 7));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("NotStarted", false, "training_log.phase_not_running"), (result.Value.Status, result.Value.CanEdit, result.Value.BlockedCode));
    }

    // @BR-f14-chinh-hanh-vi-nho-002: phase Đã kết thúc (05/12), ngày 30/11 chưa có nhật ký → xem được, lý do riêng phase_ended
    [Fact]
    public async Task BR002_EndedPhase_NewLogBlockedWithOwnCode()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        phase.End(D(12, 5), "Đạt mục tiêu");

        var result = await GetAsync(D(12, 9), D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("NotStarted", false, "training_log.phase_ended"), (result.Value.Status, result.Value.CanEdit, result.Value.BlockedCode));
    }

    // @BR-f12-nhat-ky-checkin-005: coaching Đã kết thúc, có nhật ký → chỉ đọc, vẫn trả set
    [Fact]
    public async Task BR005_CoachingEnded_ReadOnly()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        StartLog(phase, D(11, 30), D(12, 7), (1, 1, 50m, 8));
        _f.Student.ChangeCoachingStatus(CoachingStatus.Ended, "Hết hợp đồng", Guid.NewGuid(), At);

        var result = await GetAsync(D(12, 7), D(11, 30));

        Assert.Equal((false, "training_log.coaching_ended"), (result.Value.CanEdit, result.Value.BlockedCode));
        Assert.Single(result.Value.Exercises[0].Sets);
    }

    // ngày nghỉ (thứ Ba), không có nhật ký → 404 training_log.no_session
    [Fact]
    public async Task RestDay_NoLog_NotFound()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await GetAsync(D(12, 1), D(12, 1));

        Assert.False(result.IsSuccess);
        Assert.Equal(("training_log.no_session", ErrorKind.NotFound), (result.Error!.Code, result.Error.Kind));
    }

    // nhật ký F08 cũ (Record, không bản chụp) → chỉ xem, bài dựng từ set, kế hoạch rỗng
    [Fact]
    public async Task LegacyLog_ReadOnly()
    {
        var squat = Guid.NewGuid();
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        _logs.Add(SessionLog.Record(_f.Student.Id, phase.Id, D(11, 30), "Push", SessionLogStatus.Completed,
            [new SetEntry(squat, "Squat", 80m, 5), new SetEntry(squat, "Squat", 80m, 4)], At));

        var result = await GetAsync(D(12, 7), D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((false, "training_log.not_editable", "Completed"), (result.Value.CanEdit, result.Value.BlockedCode, result.Value.Status));
        var exercise = Assert.Single(result.Value.Exercises);
        Assert.Equal(("Squat", 0, "", ""), (exercise.Name, exercise.PlannedSets, exercise.PlannedReps, exercise.PlannedRir));
        Assert.Equal(720m, exercise.Volume);
        Assert.Equal([(1, 5), (2, 4)], exercise.Sets.Select(x => (x.Number, x.Reps)).ToArray()); // set F08 không có số → 1, 2 theo thứ tự
    }
}
