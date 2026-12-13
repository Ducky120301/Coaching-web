using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ResumeShiftHandlerTests
{
    private const string AnyVersion = "AQ==";
    private static readonly DateOnly Jan5 = new(2027, 1, 5);

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Program _program;
    private readonly Phase _phase2;

    public ResumeShiftHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        var student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(student);
        _program = Program.Create(coachId, student.Id);
        _phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        _phase2.Pause(D(12, 4));
        _phases.Program.Add(_phase2);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Scheduled(string name, DateOnly start)
    {
        var phase = LifecyclePhases.Scheduled(_program, name, start);
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> ResumeAsync(IReadOnlyList<ConfirmedShiftDto>? shifts)
    {
        var clock = new FakeClock(D(12, 9));
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new ResumePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(_phase2.Id, new ResumePhaseCommand(AnyVersion, true, null, shifts));
    }

    private static IReadOnlyList<ShiftItemDto> ShiftsOf(Error error) => (IReadOnlyList<ShiftItemDto>)error.Extensions!["shifts"]!;

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-024: dừng 5 ngày (04/12 → 09/12) làm chồng phase 3 hẹn 08/12 mà coach chưa xác nhận → 409 shift_confirmation_required kèm đề xuất
    // phase 3 → 13/12; phase 2 vẫn Tạm dừng, phase 3 giữ 08/12, không lưu gì
    [Fact]
    public async Task BR024_Resume_overlapping_a_scheduled_phase_needs_confirmation()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));

        var result = await ResumeAsync(null);

        Assert.Equal(("phase.shift_confirmation_required", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(new[] { new ShiftItemDto(phase3.Id, "Phase 3", D(12, 8), D(12, 13)) }, ShiftsOf(result.Error));
        Assert.Equal((PhaseStatus.Paused, D(12, 8)), (_phase2.Status, phase3.StartDate));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-024 @BR-f10-chuyen-phase-030 @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-002: xác nhận → phase 2
    // Đang chạy, phase 3 → 13/12, phase 4 dây chuyền 05/01 → 10/01; mọi thay đổi một lần lưu; mỗi phase lùi một dòng phase.shifted (lùi phase xa trước)
    [Fact]
    public async Task BR024_Confirmed_shifts_are_applied_farthest_first_in_one_save()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));
        var phase4 = Scheduled("Phase 4", Jan5);

        var result = await ResumeAsync([new ConfirmedShiftDto(phase3.Id, D(12, 13)), new ConfirmedShiftDto(phase4.Id, new DateOnly(2027, 1, 10))]);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Running, D(12, 13), 4, new DateOnly(2027, 1, 10)),
            (_phase2.Status, phase3.StartDate, phase3.Weeks, phase4.StartDate));
        Assert.Equal(1, _unitOfWork.SaveCount);
        var shifted = _audit.Entries.Where(e => e.Action == "phase.shifted").ToList();
        Assert.Equal(new[] { phase4.Id.ToString(), phase3.Id.ToString() }, shifted.Select(e => e.EntityId));
        var details = PhaseAudit.ParseDetails(shifted[1].Details)!;
        Assert.Equal(((DateOnly?)D(12, 8), (DateOnly?)D(12, 13)), (details.PreviousStart, details.NewStart));
        Assert.Single(_audit.Entries, e => e.Action == "phase.resumed");
    }

    // NFR-f10-chuyen-phase-003: xác nhận một đề xuất khác đề xuất tính lại → 409 shift_stale kèm đề xuất mới; không lưu gì
    [Fact]
    public async Task NFR003_Stale_confirmation_is_rejected_with_the_new_proposal()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));

        var result = await ResumeAsync([new ConfirmedShiftDto(phase3.Id, D(12, 15))]);

        Assert.Equal(("phase.shift_stale", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(D(12, 13), Assert.Single(ShiftsOf(result.Error)).NewStart);
        Assert.Equal(PhaseStatus.Paused, _phase2.Status);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-024: không chồng (phase 3 hẹn 20/12) → tiếp tục ngay, không cần xác nhận, không dòng phase.shifted
    [Fact]
    public async Task BR024_Resume_without_overlap_needs_no_confirmation()
    {
        var phase3 = Scheduled("Phase 3", D(12, 20));

        var result = await ResumeAsync([]);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(D(12, 20), phase3.StartDate);
        Assert.DoesNotContain(_audit.Entries, e => e.Action == "phase.shifted");
    }
}
