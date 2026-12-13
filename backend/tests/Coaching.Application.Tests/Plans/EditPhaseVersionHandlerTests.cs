using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class EditPhaseVersionHandlerTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private const string AnyVersion = "AQ==";

    private readonly VersionHandlers _h = new();
    private readonly Student _student;

    public EditPhaseVersionHandlerTests()
    {
        _student = PlanFakes.Student(_h.Coach.CoachId);
        _h.Students.Students.Add(_student);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static SavePhaseCommand Body(Phase p, string goal) =>
        new(p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, goal, p.ScheduleNote, null, AnyVersion);

    /// <summary>Phase 2 Đang chạy + Bản 2 chờ hiệu lực <paramref name="effective"/> (mục tiêu "Giảm tải vai"), tạo qua handler lúc hôm nay 23/11.</summary>
    private async Task<(Phase Phase, PhaseVersion V2)> RunningWithPendingAsync(DateOnly effective)
    {
        var phase = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false);
        _h.Phases.Phases.Add(phase);
        var created = await _h.Create(Today).HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, effective, "vai trái mỏi", Body(phase, "Giảm tải vai")));
        Assert.True(created.IsSuccess, created.Error?.Code);
        _h.Audit.Entries.Clear();
        return (phase, phase.PendingVersion!);
    }

    // @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-020: sửa bản chờ → nội dung + ngày mới, một dòng lịch sử phase.version_updated của coach
    [Fact]
    public async Task BR013_Updating_a_pending_version_records_one_history_line()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));

        var result = await _h.Update(Today).HandleAsync(phase.Id, v2.Id,
            new PhaseVersionCommand(AnyVersion, D(11, 30), "vai trái mỏi", Body(phase, "Giảm tải vai, thêm cardio")));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((D(11, 30), "Giảm tải vai, thêm cardio"), (v2.EffectiveDate, v2.Content.Goal));
        Assert.Equal(new[] { (PhaseAudit.VersionUpdated, false) }, _h.Audit.Entries.Select(e => (e.Action, e.System)));
    }

    // @BR-f06b-phien-ban-giao-an-027: sửa bản chờ cho nội dung không đủ điều kiện phát hành → 400 phase.not_publishable, bản chờ giữ nguyên
    [Fact]
    public async Task BR027_Updating_a_pending_version_to_unpublishable_content_is_rejected()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));
        var saves = _h.UnitOfWork.SaveCount;

        var error = (await _h.Update(Today).HandleAsync(phase.Id, v2.Id,
            new PhaseVersionCommand(AnyVersion, D(11, 28), "vai trái mỏi", Body(phase, "Giảm tải vai") with { Sessions = [] }))).Error!;

        Assert.Equal(PhaseStateCodes.NotPublishable, error.Code);
        Assert.Equal(saves, _h.UnitOfWork.SaveCount);
        Assert.Empty(_h.Audit.Entries);
        Assert.NotEmpty(v2.Content.Sessions);
    }

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-020: huỷ bản chờ → Đã huỷ, một dòng phase.version_cancelled của coach
    [Fact]
    public async Task BR014_Cancelling_a_pending_version_records_one_history_line()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));

        var result = await _h.Cancel(Today).HandleAsync(phase.Id, v2.Id, new CancelPhaseVersionCommand(AnyVersion));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseVersionStatus.Cancelled, v2.Status);
        Assert.Equal(new[] { (PhaseAudit.VersionCancelled, false) }, _h.Audit.Entries.Select(e => (e.Action, e.System)));
    }

    // @BR-f06b-phien-ban-giao-an-015: huỷ Bản 1 → 409 phase.version_locked, không lịch sử; phiên bản lạ → 404 phase.version_not_found
    [Fact]
    public async Task BR015_Versions_in_effect_are_locked_and_unknown_versions_are_not_found()
    {
        var (phase, _) = await RunningWithPendingAsync(D(11, 28));
        var saves = _h.UnitOfWork.SaveCount;

        var locked = (await _h.Cancel(Today).HandleAsync(phase.Id, phase.Versions[0].Id, new CancelPhaseVersionCommand(AnyVersion))).Error!;
        var missing = (await _h.Cancel(Today).HandleAsync(phase.Id, Guid.NewGuid(), new CancelPhaseVersionCommand(AnyVersion))).Error!;

        Assert.Equal((PhaseStateCodes.VersionLocked, ErrorKind.Conflict), (locked.Code, locked.Kind));
        Assert.Equal(PhaseErrors.VersionNotFound, missing);
        Assert.Equal(saves, _h.UnitOfWork.SaveCount);
        Assert.Empty(_h.Audit.Entries);
    }

    // @ADR-f06b-phien-ban-giao-an-003: hôm nay 24/11, bản chờ 24/11 chưa áp dụng → cổng lệnh áp dụng trước (Hệ thống, lưu ngay) rồi mới tạo Bản 3
    [Fact]
    public async Task ADR003_The_gate_applies_a_due_version_before_the_command()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 24));
        var saves = _h.UnitOfWork.SaveCount;

        var result = await _h.Create(D(11, 24)).HandleAsync(phase.Id,
            new PhaseVersionCommand(AnyVersion, D(11, 28), "chỉnh thêm", Body(phase, "Giảm tải vai, thêm cardio")));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseVersionStatus.Applied, v2.Status);
        Assert.Equal(new[] { (PhaseAudit.VersionApplied, true), (PhaseAudit.VersionCreated, false) },
            _h.Audit.Entries.Select(e => (e.Action, e.System)));
        Assert.Equal(saves + 2, _h.UnitOfWork.SaveCount);
    }

    // @ADR-f06b-phien-ban-giao-an-003: worker / đọc — RunAsync áp dụng bản tới hạn của phase Đang chạy (Hệ thống) và lưu
    [Fact]
    public async Task ADR003_RunAsync_applies_due_versions_as_system()
    {
        var coachId = Guid.NewGuid();
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var program = Program.Create(coachId, student.Id);
        var programs = new FakeProgramRepository();
        programs.Programs.Add(program);
        var phases = new LifecyclePhaseRepository();
        var phase2 = LifecyclePhases.Running(program, "Phase 2", Start);
        phase2.CreateVersion(phase2.CaptureContent() with { Goal = "Giảm tải vai" }, D(11, 24), "vai trái mỏi", Today, Guid.NewGuid(),
            DateTimeOffset.UnixEpoch);
        phases.Program.Add(phase2);
        var audit = new FakeAuditLog();
        var unitOfWork = new FakeUnitOfWork();

        Assert.True(await new PhaseActivation(new FakeClock(D(11, 24)), unitOfWork, programs, students, phases, audit).RunAsync(program.Id));

        Assert.Equal(("Giảm tải vai", 1), (phase2.Goal, unitOfWork.SaveCount));
        Assert.Contains(phase2.Id, phases.Loaded);
        Assert.Equal((PhaseAudit.VersionApplied, true), (Assert.Single(audit.Entries).Action, audit.Entries[0].System));
    }

    // @BR-f06b-phien-ban-giao-an-016 @ADR-f06b-phien-ban-giao-an-003: kết thúc — bản tới hạn áp dụng trước (Hệ thống), bản chờ sau đó → chưa áp dụng
    [Fact]
    public async Task BR016_Ending_applies_due_and_marks_later_pending_not_applied()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));
        var phases = new LifecyclePhaseRepository();
        phases.Program.Add(phase);

        var result = await new EndPhaseHandler(_h.Coach.Coach, _h.Students, phases, _h.UnitOfWork, _h.Audit, new FakeClock(D(11, 26)))
            .HandleAsync(phase.Id, new EndPhaseCommand(AnyVersion, Conclusion: "Hoàn thành phase"));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseVersionStatus.NotApplied, v2.Status);
        Assert.Equal(new[] { PhaseAudit.Ended }, _h.Audit.Entries.Select(e => e.Action));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-015: huỷ / sửa bản đã tới hạn mà chưa áp dụng → cổng áp dụng trước (Hệ thống), rồi
    // bản đó đã có hiệu lực nên 409 phase.version_locked; không còn bản chờ "ma" lọt qua kiểm
    [Fact]
    public async Task ADR003_Cancelling_or_updating_a_due_version_applies_it_first_then_reports_locked()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 24));

        var cancel = await _h.Cancel(D(11, 24)).HandleAsync(phase.Id, v2.Id, new CancelPhaseVersionCommand(AnyVersion));
        var update = await _h.Update(D(11, 24)).HandleAsync(phase.Id, v2.Id,
            new PhaseVersionCommand(AnyVersion, D(11, 30), "vai trái mỏi", Body(phase, "Giảm tải vai, thêm cardio")));

        Assert.Equal(PhaseStateCodes.VersionLocked, cancel.Error!.Code);
        Assert.Equal(PhaseStateCodes.VersionLocked, update.Error!.Code);
        Assert.Equal(PhaseVersionStatus.Applied, v2.Status);
        Assert.Equal(PhaseAudit.VersionApplied, _h.Audit.Entries[0].Action);
    }

    // @ADR-f06b-phien-ban-giao-an-003: áp dụng bản tới hạn ghi log Information (phaseId, số bản) — tech-design §8 Monitoring
    [Fact]
    public async Task ADR003_Applying_a_due_version_logs_phase_and_number()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 24));
        var logger = new ListLogger<PhaseActivation>();
        var activation = new PhaseActivation(new FakeClock(D(11, 24)), _h.UnitOfWork, new FakeProgramRepository(), _h.Students, _h.Phases, _h.Audit, logger);

        Assert.Same(v2, activation.ApplyDueVersion(phase, D(11, 24)));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Information, entry.Level);
        Assert.Contains(phase.Id.ToString(), entry.Message);
        Assert.Contains("2", entry.Message);
    }
}

internal sealed class ListLogger<T> : Microsoft.Extensions.Logging.ILogger<T>
{
    public List<(Microsoft.Extensions.Logging.LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
}
