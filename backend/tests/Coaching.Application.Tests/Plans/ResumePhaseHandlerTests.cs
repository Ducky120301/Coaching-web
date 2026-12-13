using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ResumePhaseHandlerTests
{
    private const string AnyVersion = "AQ==";

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public ResumePhaseHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase PausedOn(DateOnly pausedOn)
    {
        var phase = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        phase.Pause(pausedOn);
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> ResumeAsync(Phase phase, DateOnly today, bool? confirmed = true)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new ResumePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(phase.Id, new ResumePhaseCommand(AnyVersion, confirmed));
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-029: dừng 04/12, tiếp tục 09/12 → Đang chạy, kết thúc 12/12; một dòng
    // phase.resumed "Tạm dừng → Đang chạy", dừng 5 ngày, kết thúc 07/12 → 12/12; khoá chương trình, lưu một lần
    [Fact]
    public async Task BR018_Resuming_a_paused_phase()
    {
        var phase2 = PausedOn(D(12, 4));

        var result = await ResumeAsync(phase2, D(12, 9));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Running", D(12, 12)), (result.Value.Status, result.Value.EndDate));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.resumed", false), (entry.Action, entry.System));
        var details = PhaseAudit.ParseDetails(entry.Details)!;
        Assert.Equal(("Paused", "Running", (int?)5, (DateOnly?)D(12, 7), (DateOnly?)D(12, 12)),
            (details.From, details.To, details.PausedDays, details.PreviousEnd, details.NewEnd));
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f10-chuyen-phase-019: chưa xác nhận lịch → 400 phase.resume_schedule_unconfirmed trước khi khoá; phase vẫn Tạm dừng, ngày kết thúc không đổi
    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task BR019_Resuming_without_schedule_confirmation_is_rejected(bool? confirmed)
    {
        var phase2 = PausedOn(D(12, 4));

        var result = await ResumeAsync(phase2, D(12, 9), confirmed);

        Assert.Equal(("phase.resume_schedule_unconfirmed", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((PhaseStatus.Paused, D(12, 7), 0), (phase2.Status, phase2.EndDate, _phases.LockCalls));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-018: phase Đang chạy → 409 phase.resume_not_paused
    [Fact]
    public async Task BR018_Resuming_a_running_phase_is_rejected()
    {
        var phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        _phases.Program.Add(phase2);

        var result = await ResumeAsync(phase2, D(12, 9));

        Assert.Equal(("phase.resume_not_paused", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → 409 phase.student_ended; phase vẫn Tạm dừng
    [Fact]
    public async Task BR025_Resuming_is_rejected_when_the_student_ended_coaching()
    {
        var phase2 = PausedOn(D(12, 1));
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await ResumeAsync(phase2, D(12, 4));

        Assert.Equal(("phase.student_ended", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(PhaseStatus.Paused, phase2.Status);
        AssertNothingSaved();
    }

    // @ADR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-022: bản chờ hiệu lực đúng ngày tạm dừng 04/12 → tiếp tục 06/12 lùi sang 06/12 = hôm nay → được áp
    // dụng ngay sau khi tiếp tục (Hệ thống ghi phase.version_applied)
    [Fact]
    public async Task ADR008_Pending_version_shifted_to_today_is_applied_after_resuming()
    {
        var phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        phase2.CreateVersion(phase2.CaptureContent() with { Goal = "Bản chờ" }, D(12, 4), "Đổi mục tiêu", D(12, 3), Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(7)));
        phase2.Pause(D(12, 4));
        _phases.Program.Add(phase2);

        var result = await ResumeAsync(phase2, D(12, 6));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((2, D(12, 6)), (phase2.CurrentVersion!.Number, phase2.CurrentVersion.EffectiveDate));
        Assert.Contains(_audit.Entries, e => e.Action == "phase.version_applied" && e.System);
        Assert.Contains(_audit.Entries, e => e.Action == "phase.resumed" && !e.System);
    }
}
