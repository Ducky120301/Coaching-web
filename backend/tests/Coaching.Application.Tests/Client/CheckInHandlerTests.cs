using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>ICheckInRepository trong bộ nhớ (F12): check-in theo (học viên, ngày).</summary>
internal sealed class FakeCheckInRepository : ICheckInRepository
{
    public List<CheckIn> CheckIns { get; } = [];

    public Task<CheckIn?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        Task.FromResult(CheckIns.FirstOrDefault(c => c.StudentId == studentId && c.Date == date));

    public Task<IReadOnlyList<CheckIn>> ListAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CheckIn>>(CheckIns.Where(c => c.StudentId == studentId && c.Date >= from && c.Date <= to)
            .OrderBy(c => c.Date).ToList());

    public void Add(CheckIn checkIn) => CheckIns.Add(checkIn);
}

/// <summary>F12 Task 9 — GET / PUT /api/client/me/check-ins/{date}.</summary>
public sealed class CheckInHandlerTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7));

    private readonly ClientFixture _f = new();
    private readonly FakeSessionLogRepository _logs = new();
    private readonly FakeCheckInRepository _checkIns = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private GetMyCheckInHandler Get(DateOnly today) => new(_f.Reader(today), _checkIns, _logs);

    private Task<Result<MyCheckInDto>> GetAsync(DateOnly today, DateOnly date) => Get(today).HandleAsync(date);

    private Task<Result<MyCheckInDto>> SaveAsync(DateOnly today, DateOnly date, SaveCheckInCommand command) =>
        new SaveMyCheckInHandler(_f.Reader(today), _checkIns, _f.UnitOfWork, new FakeClock(today), Get(today)).HandleAsync(date, command);

    private static SaveCheckInCommand Weight(decimal kg) => new(kg, null, null, null, null, null, null);

    private SessionLog StartLog(Phase phase, DateOnly date) =>
        SessionLog.Start(_f.Student.Id, phase.Id, date, date, StudentSchedule.Of(phase, [], date).SessionsOn(date).First().Content, At);

    private Phase RunningPhase() => _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

    // @BR-f12-nhat-ky-checkin-036: nhật ký hôm nay quyết định buổi thực tế
    [Theory]
    [InlineData("Completed")]
    [InlineData("Skipped")]
    [InlineData("Draft")]
    public async Task BR036_ActualSessionFromLog(string status)
    {
        var phase = RunningPhase();
        var log = StartLog(phase, D(11, 30));
        log.RecordSet(1, 1, 50m, 8, At);
        if (status == "Completed")
            log.Complete(At);
        else if (status == "Skipped")
            log.Skip(At);
        _logs.Add(log);

        var result = await GetAsync(D(11, 30), D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(new MyActualSessionDto("Push", status), result.Value.ActualSession);
    }

    // @BR-f12-nhat-ky-checkin-044: chưa ghi nhật ký → buổi dự kiến "NotLogged"; ngày nghỉ → null
    [Fact]
    public async Task BR044_NoLog_PlannedOrRest()
    {
        RunningPhase();

        var planned = await GetAsync(D(11, 30), D(11, 30));
        var rest = await GetAsync(D(12, 1), D(12, 1));

        Assert.Equal(new MyActualSessionDto("Push", "NotLogged"), planned.Value.ActualSession);
        Assert.Null(rest.Value.ActualSession);
    }

    // @BR-f12-nhat-ky-checkin-037: không có phase → vẫn check-in; bộ chỉ số mặc định theo thứ tự; không có tuần
    [Fact]
    public async Task BR037_NoPhase_StillCheckIn()
    {
        var saved = await SaveAsync(D(11, 30), D(11, 30), Weight(72.2m));
        var read = await GetAsync(D(11, 30), D(11, 30));

        Assert.True(saved.IsSuccess, saved.Error?.Code);
        Assert.Equal(72.2m, read.Value.Values.WeightKg);
        Assert.Equal(["Weight", "Steps", "Sleep", "Adherence"], read.Value.Metrics);
        Assert.Null(read.Value.WeekNumber);
        Assert.Null(read.Value.ActualSession);
        Assert.True(read.Value.CanEdit);
    }

    // @BR-f12-nhat-ky-checkin-037: phase Tạm dừng vẫn check-in
    [Fact]
    public async Task BR037_PausedPhase_StillCheckIn()
    {
        var phase = RunningPhase();
        phase.Pause(D(12, 4));

        var saved = await SaveAsync(D(12, 5), D(12, 5), Weight(72m));

        Assert.True(saved.IsSuccess, saved.Error?.Code);
        Assert.Equal(72m, saved.Value.Values.WeightKg);
    }

    // @BR-f12-nhat-ky-checkin-029: lưu lần hai thay toàn bộ, vẫn một dòng
    [Fact]
    public async Task BR029_SaveTwice_UpdatesSameRow_ReplacesAll()
    {
        await SaveAsync(D(11, 23), D(11, 23), new SaveCheckInCommand(72.2m, null, 7m, null, null, null, null));

        var second = await SaveAsync(D(11, 23), D(11, 23), Weight(72.2m));

        Assert.True(second.IsSuccess, second.Error?.Code);
        var row = Assert.Single(_checkIns.CheckIns);
        Assert.Equal((72.2m, (decimal?)null), (row.WeightKg, row.SleepHours));
        Assert.Null(second.Value.Values.SleepHours);
    }

    // @BR-f12-nhat-ky-checkin-039: ngày đã qua ghi được
    [Fact]
    public async Task BR039_PastDay_Allowed()
    {
        var result = await SaveAsync(D(11, 23), D(11, 20), Weight(72m));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(D(11, 20), Assert.Single(_checkIns.CheckIns).Date);
    }

    // @BR-f12-nhat-ky-checkin-028: ngày tương lai bị chặn (400 training_log.future_day)
    [Fact]
    public async Task BR028_FutureDay_Rejected()
    {
        var result = await SaveAsync(D(11, 23), D(11, 24), Weight(72m));

        Assert.Equal(("training_log.future_day", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_checkIns.CheckIns);
    }

    // Chỉ số sai từ Domain → 400 checkin.value_invalid, không lưu
    [Fact]
    public async Task BR030_InvalidValue_400()
    {
        var result = await SaveAsync(D(11, 23), D(11, 23), new SaveCheckInCommand(null, null, null, 0, null, null, null));

        Assert.Equal(("checkin.value_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_checkIns.CheckIns);
    }

    [Fact]
    public async Task Recent_SevenDaysEndingAtDate()
    {
        await SaveAsync(D(11, 23), D(11, 20), new SaveCheckInCommand(71m, 8000, 7m, null, null, null, null));

        var result = await GetAsync(D(11, 23), D(11, 23));

        var recent = result.Value.Recent;
        Assert.Equal(7, recent.Count);
        Assert.Equal((D(11, 17), D(11, 23)), (recent[0].Date, recent[6].Date));
        Assert.Equal(new MyCheckInDayDto(D(11, 20), 71m, 8000, 7m), recent[3]);
        Assert.All(recent.Where(d => d.Date != D(11, 20)), d => Assert.Equal((null, null, null), (d.WeightKg, d.Steps, d.SleepHours)));
    }

    // @BR-f12-nhat-ky-checkin-006: coaching Đã kết thúc → GET không sửa được; PUT 409
    [Fact]
    public async Task BR006_CoachingEnded_BlockedAndConflict()
    {
        _f.Student.ChangeCoachingStatus(CoachingStatus.Ended, "Hết hợp đồng", Guid.NewGuid(), At);

        var read = await GetAsync(D(11, 23), D(11, 23));
        var save = await SaveAsync(D(11, 23), D(11, 23), Weight(72m));

        Assert.Equal((false, "training_log.coaching_ended"), (read.Value.CanEdit, read.Value.BlockedCode));
        Assert.Equal(("training_log.coaching_ended", ErrorKind.Conflict), (save.Error!.Code, save.Error.Kind));
        Assert.Empty(_checkIns.CheckIns);
    }

    // @ADR-f12-nhat-ky-checkin-006: JSON số thập phân / ngoài khoảng của điểm tuân thủ, số bước → 400 checkin.value_invalid (không phải lỗi bind chung)
    [Theory]
    [InlineData(7.5, null, "Tuân thủ tập")]
    [InlineData(300.0, null,"Tuân thủ tập")]
    [InlineData(null, 7.5, "Tuân thủ ăn")]
    public void ADR006_Request_FractionalOrOverflow_ValueInvalid(double? training, double? diet, string metric)
    {
        var request = new SaveCheckInRequest(null, null, null, (decimal?)training, (decimal?)diet, null, null);

        var result = request.ToCommand();

        Assert.Equal(("checkin.value_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Contains(metric, result.Error.Message);
    }

    [Fact]
    public void ADR006_Request_FractionalSteps_ValueInvalid()
    {
        var result = new SaveCheckInRequest(null, 8000.5m, null, null, null, null, null).ToCommand();

        Assert.Equal("checkin.value_invalid", result.Error!.Code);
        Assert.Contains("Bước", result.Error.Message);
    }

    [Fact]
    public void ADR006_Request_WholeNumbers_Converted()
    {
        var result = new SaveCheckInRequest(72.2m, 8000m, 7.5m, 8m, 9m, 80m, "ok").ToCommand();

        Assert.Equal(new SaveCheckInCommand(72.2m, 8000, 7.5m, 8, 9, 80m, "ok"), result.Value);
    }
    // NFR-f12-nhat-ky-checkin-004: máy kia vừa tạo check-in ngày này → lần lưu đầu va unique → lần hai Correct: một dòng, giá trị thay toàn bộ
    [Fact]
    public async Task NFR004_UniqueCollision_RetriesWithCorrect()
    {
        var unitOfWork = new CollidingUnitOfWork
        {
            OnCollision = () =>
            {
                _checkIns.CheckIns.Clear(); // bản của lệnh này bị rollback
                _checkIns.Add(CheckIn.Record(_f.Student.Id, D(11, 30), new CheckInValues(71m, 5000, null, null, null, null, null), At));
            },
        };
        var handler = new SaveMyCheckInHandler(_f.Reader(D(11, 30)), _checkIns, unitOfWork, new FakeClock(D(11, 30)), Get(D(11, 30)));

        var result = await handler.HandleAsync(D(11, 30), Weight(72.2m));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((2, 1), (unitOfWork.Attempts, unitOfWork.SaveCount));
        var row = Assert.Single(_checkIns.CheckIns);
        Assert.Equal((72.2m, (int?)null), (row.WeightKg, row.Steps));
    }

    // NFR-f12-nhat-ky-checkin-004: chỉ chạy lại một lần — va lần hai thì ném ra
    [Fact]
    public async Task NFR004_SecondCollision_Propagates()
    {
        var unitOfWork = new CollidingUnitOfWork { Collisions = 2, OnCollision = _checkIns.CheckIns.Clear };
        var handler = new SaveMyCheckInHandler(_f.Reader(D(11, 30)), _checkIns, unitOfWork, new FakeClock(D(11, 30)), Get(D(11, 30)));

        await Assert.ThrowsAsync<UniqueConstraintException>(() => handler.HandleAsync(D(11, 30), Weight(72.2m)));
        Assert.Equal(2, unitOfWork.Attempts);
    }
}
