using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ExtendPhaseHandlerTests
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
    private readonly Phase _phase2;

    public ExtendPhaseHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
        _phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        _phases.Program.Add(_phase2);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> ExtendAsync(int? weeks, DateOnly today, IReadOnlyList<ConfirmedShiftDto>? shifts = null,
        string? reason = null)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new ExtendPhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(_phase2.Id, new ExtendPhaseCommand(AnyVersion, weeks, reason, shifts));
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-029: gia hạn 1 tuần kèm lý do → 5 tuần, kết thúc 14/12; một dòng
    // phase.extended (1 tuần, 07/12 → 14/12, lý do)
    [Fact]
    public async Task BR008_Extending_a_running_phase()
    {
        var result = await ExtendAsync(1, D(12, 4), reason: "Chấn thương nhẹ");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((5, D(12, 14)), (result.Value.Weeks, result.Value.EndDate));
        var entry = Assert.Single(_audit.Entries);
        var details = PhaseAudit.ParseDetails(entry.Details)!;
        Assert.Equal(("phase.extended", (int?)1, (DateOnly?)D(12, 7), (DateOnly?)D(12, 14), "Chấn thương nhẹ"),
            (entry.Action, details.WeeksAdded, details.PreviousEnd, details.NewEnd, details.Reason));
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f10-chuyen-phase-012: chồng phase 3 Đã lên lịch 08/12 mà chưa xác nhận → 409 kèm đề xuất 15/12; phase 2 giữ 4 tuần, không lịch sử
    [Fact]
    public async Task BR012_Extension_overlapping_a_scheduled_phase_needs_confirmation()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await ExtendAsync(1, D(12, 4));

        Assert.Equal(("phase.shift_confirmation_required", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        var proposal = (IReadOnlyList<ShiftItemDto>)result.Error.Extensions!["shifts"]!;
        Assert.Equal(new[] { new ShiftItemDto(phase3.Id, "Phase 3", D(12, 8), D(12, 15)) }, proposal);
        Assert.Equal((4, D(12, 8)), (_phase2.Weeks, phase3.StartDate));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-030: xác nhận → phase 3 15/12, phase 4 dây chuyền 12/01; một lần lưu
    [Fact]
    public async Task BR012_Confirmed_extension_shifts_the_scheduled_phases()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", new DateOnly(2027, 1, 5)));

        var result = await ExtendAsync(1, D(12, 4),
            [new ConfirmedShiftDto(phase3.Id, D(12, 15)), new ConfirmedShiftDto(phase4.Id, new DateOnly(2027, 1, 12))]);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((D(12, 14), D(12, 15), new DateOnly(2027, 1, 12)), (_phase2.EndDate, phase3.StartDate, phase4.StartDate));
        Assert.Equal(2, _audit.Entries.Count(e => e.Action == "phase.shifted"));
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f10-chuyen-phase-012: phase kế tiếp còn Nháp không tính chồng → gia hạn ngay
    [Fact]
    public async Task BR012_Draft_next_phase_does_not_block_the_extension()
    {
        Add(LifecyclePhases.Draft(_program, "Phase 3", D(12, 8)));

        var result = await ExtendAsync(1, D(12, 4));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(D(12, 14), result.Value.EndDate);
    }

    // @BR-f10-chuyen-phase-009: 0 tuần → 400 phase.extend_weeks_invalid trước khi khoá
    [Fact]
    public async Task BR009_Zero_weeks_is_rejected_before_locking()
    {
        var result = await ExtendAsync(0, D(12, 4));

        Assert.Equal(("phase.extend_weeks_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-011: hôm nay 20/12, gia hạn 1 tuần → 14/12 trước hôm nay → 400 phase.extend_end_past; không lưu
    [Fact]
    public async Task BR011_Extension_ending_before_today_is_rejected()
    {
        var result = await ExtendAsync(1, D(12, 20));

        Assert.Equal(("phase.extend_end_past", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(4, _phase2.Weeks);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → 409 phase.student_ended
    [Fact]
    public async Task BR025_Extension_is_rejected_when_the_student_ended_coaching()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await ExtendAsync(1, D(12, 4));

        Assert.Equal(("phase.student_ended", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        AssertNothingSaved();
    }
}
