using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class EndPhaseConclusionHandlerTests
{
    private const string AnyVersion = "AQ==";

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public EndPhaseConclusionHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<EndPhaseResultDto>> EndAsync(Phase phase, DateOnly today, string? conclusion, string? nextPhaseNote = null,
        string? nextStart = null) =>
        new EndPhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, new FakeClock(today))
            .HandleAsync(phase.Id, new EndPhaseCommand(AnyVersion, nextStart, null, conclusion, nextPhaseNote));

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @ADR-f10-chuyen-phase-004: kết luận + lý do lưu cùng lần kết thúc, kèm trong DTO admin
    [Fact]
    public async Task BR002_Ending_saves_conclusion_and_next_phase_note()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 4), "Đạt mục tiêu", "Chuyển sang Lean bulk 6 tuần, +150 kcal");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Ended", "Đạt mục tiêu", "Chuyển sang Lean bulk 6 tuần, +150 kcal"),
            (result.Value.Phase.Status, result.Value.Phase.Conclusion, result.Value.Phase.NextPhaseNote));
        // @BR-f10-chuyen-phase-006: thời điểm kết luận trả theo giờ Việt Nam như PUT …/conclusion và /summary
        Assert.Equal(TimeSpan.FromHours(7), result.Value.Phase.ConclusionUpdatedAt!.Value.Offset);
    }

    // @BR-f10-chuyen-phase-002: thiếu kết luận → 400 phase.conclusion_required trước khi khoá; phase vẫn Đang chạy
    [Fact]
    public async Task BR002_Missing_conclusion_is_rejected_before_locking()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 4), "   ");

        Assert.Equal(("phase.conclusion_required", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((PhaseStatus.Running, 0, 0), (phase2.Status, _phases.LockCalls, _unitOfWork.SaveCount));
    }

    // @BR-f10-chuyen-phase-003: kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ → kết luận không được lưu, phase vẫn Đang chạy
    [Fact]
    public async Task BR003_Rejected_end_does_not_store_the_conclusion()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await EndAsync(phase2, D(12, 10), "Đạt mục tiêu", nextStart: "2026-12-09");

        Assert.Equal("phase.next_start_invalid", result.Error!.Code);
        Assert.Equal((PhaseStatus.Running, (string?)null), (phase2.Status, phase2.Conclusion));
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-025: phase Tạm dừng kết thúc được, kể cả khi học viên đã kết thúc coaching
    [Fact]
    public async Task BR001_A_paused_phase_of_a_student_who_ended_coaching_can_be_ended()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        phase2.Pause(D(12, 1));
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await EndAsync(phase2, D(12, 4), "Học viên nghỉ hẳn vì chấn thương");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Ended, (DateOnly?)D(12, 4)), (phase2.Status, phase2.EndedOn));
        var details = PhaseAudit.ParseDetails(Assert.Single(_audit.Entries).Details)!;
        Assert.Equal(("Paused", "Ended"), (details.From, details.To));
    }

    // @BR-f10-chuyen-phase-006: PUT …/conclusion — sửa kết luận phase đã kết thúc, ghi người sửa (tên coach) và thời điểm; phase chưa kết thúc → 409;
    // trống → 400, giữ kết luận cũ
    [Fact]
    public async Task BR006_Revising_the_conclusion_of_an_ended_phase()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var running = Add(LifecyclePhases.Running(_program, "Phase 3", D(11, 10)));
        phase2.End(D(12, 4), "Đạt cân nặng");
        var handler = new ReviseConclusionHandler(_coach, _phases, _unitOfWork, new FakeClock(D(12, 10), new TimeOnly(8, 30)));

        var revised = await handler.HandleAsync(phase2.Id, new ReviseConclusionCommand("Đạt cân nặng và vòng eo"));
        var blank = await handler.HandleAsync(phase2.Id, new ReviseConclusionCommand("  "));
        var notEnded = await handler.HandleAsync(running.Id, new ReviseConclusionCommand("Kết luận"));

        Assert.True(revised.IsSuccess, revised.Error?.Code);
        Assert.Equal(("Đạt cân nặng và vòng eo", "Coach Duobexiuuu", new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(7))),
            (revised.Value.Conclusion, revised.Value.UpdatedBy, revised.Value.UpdatedAt!.Value));
        Assert.Equal(("phase.conclusion_required", ErrorKind.Validation), (blank.Error!.Code, blank.Error.Kind));
        Assert.Equal(("phase.conclusion_not_ended", ErrorKind.Conflict), (notEnded.Error!.Code, notEnded.Error.Kind));
        Assert.Equal("Đạt cân nặng và vòng eo", phase2.Conclusion);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }
}
