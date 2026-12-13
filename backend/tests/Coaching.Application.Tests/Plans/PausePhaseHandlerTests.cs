using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Plans;

public sealed class PausePhaseHandlerTests
{
    private const string AnyVersion = "AQ=="; // base64 hợp lệ; LifecyclePhaseRepository không so version

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly FakeSessionMoveRepository _moves = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public PausePhaseHandlerTests()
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

    private Task<Result<PhaseDetailDto>> PauseAsync(Phase phase, DateOnly today, string? reason = null)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new PausePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation, _moves)
            .HandleAsync(phase.Id, new PausePhaseCommand(AnyVersion, reason));
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @BR-f10-chuyen-phase-029 @ADR-f10-chuyen-phase-005: tạm dừng từ hôm nay; một dòng phase.paused
    // do coach, lý do đã trim, ngày kết thúc dự kiến sau thao tác; khoá chương trình; lưu một lần
    [Fact]
    public async Task BR014_Pausing_saves_the_phase_and_one_history_row()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await PauseAsync(phase2, D(12, 4), "  Chấn thương nhẹ  ");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Paused", (DateOnly?)D(12, 4)), (result.Value.Status, result.Value.PausedSince));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.paused", phase2.Id.ToString(), false), (entry.Action, entry.EntityId, entry.System));
        var details = PhaseAudit.ParseDetails(entry.Details)!;
        Assert.Equal(("Running", "Paused", "Chấn thương nhẹ", (DateOnly?)D(12, 7)), (details.From, details.To, details.Reason, details.NewEnd));
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-029: phase đã Tạm dừng → 409 phase.pause_not_running; không lưu, không lịch sử
    [Fact]
    public async Task BR014_Pausing_a_paused_phase_is_rejected()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        phase2.Pause(D(12, 1));

        var result = await PauseAsync(phase2, D(12, 4));

        Assert.Equal(("phase.pause_not_running", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(D(12, 1), phase2.PausedSince);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → 409 phase.student_ended; phase vẫn Đang chạy
    [Fact]
    public async Task BR025_Pausing_is_rejected_when_the_student_ended_coaching()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await PauseAsync(phase2, D(12, 4));

        Assert.Equal(("phase.student_ended", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(PhaseStatus.Running, phase2.Status);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-026: tạm dừng phase không đổi trạng thái coaching của học viên
    [Fact]
    public async Task BR026_Pausing_a_phase_keeps_the_coaching_status()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await PauseAsync(phase2, D(12, 4));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(CoachingStatus.Active, _student.CoachingStatus);
    }

    // @BR-f10-chuyen-phase-029: lý do tuỳ chọn tối đa 500 ký tự → 400 phase.reason_too_long, không khoá, không lưu
    [Fact]
    public async Task BR029_Reason_longer_than_500_is_rejected()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await PauseAsync(phase2, D(12, 4), new string('x', 501));

        Assert.Equal(("phase.reason_too_long", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: tạm dừng hôm nay 08/12 → huỷ lần dời có ngày gốc hoặc ngày mới từ 08/12;
    // lần dời đã qua (30/11 → 02/12) giữ nguyên
    [Fact]
    public async Task BR021_Pausing_cancels_moves_from_the_pause_day()
    {
        var phase1 = Add(LifecyclePhases.Running(_program, "Phase 1", D(11, 30)));
        _moves.Moves.Add(SessionMove.Create(phase1.Id, D(11, 30), D(12, 2)));
        _moves.Moves.Add(SessionMove.Create(phase1.Id, D(12, 7), D(12, 9)));

        var result = await PauseAsync(phase1, D(12, 8));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal([(phase1.Id, D(12, 8))], _moves.RemovedFrom);
        var kept = Assert.Single(_moves.Moves);
        Assert.Equal((D(11, 30), D(12, 2)), (kept.FromDate, kept.ToDate));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-021: tạm dừng bị từ chối → không huỷ lần dời nào
    [Fact]
    public async Task BR021_A_rejected_pause_keeps_every_move()
    {
        var phase1 = Add(LifecyclePhases.Running(_program, "Phase 1", D(11, 30)));
        phase1.Pause(D(12, 1));
        _moves.Moves.Add(SessionMove.Create(phase1.Id, D(12, 7), D(12, 9)));

        var result = await PauseAsync(phase1, D(12, 8));

        Assert.False(result.IsSuccess);
        Assert.Empty(_moves.RemovedFrom);
        Assert.Single(_moves.Moves);
    }
}
