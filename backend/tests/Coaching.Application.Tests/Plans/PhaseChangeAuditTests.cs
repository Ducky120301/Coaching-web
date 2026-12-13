using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseChangeAuditTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    // @ADR-f10-chuyen-phase-005: Details JSON của dòng F10 đọc lại đủ trường mới
    [Fact]
    public void ADR005_Change_details_round_trip()
    {
        var json = PhaseAudit.ChangeDetails(new PhaseChange(PhaseStatus.Paused, PhaseStatus.Running, D(11, 10), "Đi công tác",
            WeeksAdded: 1, PreviousEnd: D(12, 7), NewEnd: D(12, 14), PausedDays: 5, PreviousStart: D(12, 8), NewStart: D(12, 15)));

        var details = PhaseAudit.ParseDetails(json)!;

        Assert.Equal(("Paused", "Running", (DateOnly?)D(11, 10), "Đi công tác"), (details.From, details.To, details.StartDate, details.Reason));
        Assert.Equal(((int?)1, (DateOnly?)D(12, 7), (DateOnly?)D(12, 14), (int?)5, (DateOnly?)D(12, 8), (DateOnly?)D(12, 15)),
            (details.WeeksAdded, details.PreviousEnd, details.NewEnd, details.PausedDays, details.PreviousStart, details.NewStart));
    }

    // @ADR-f10-chuyen-phase-005: trường không có thì không ghi vào Details
    [Fact]
    public void ADR005_Unset_fields_are_left_out()
    {
        var json = PhaseAudit.ChangeDetails(new PhaseChange(StartDate: D(12, 15), PreviousStart: D(12, 8), NewStart: D(12, 15)));

        Assert.DoesNotContain("\"from\"", json);
        Assert.DoesNotContain("\"reason\"", json);
        Assert.DoesNotContain("\"weeksAdded\"", json);
        Assert.Null(PhaseAudit.ParseDetails(json)!.From);
    }

    // @ADR-f10-chuyen-phase-005: nhãn tiếng Việt của bốn action mới
    [Theory]
    [InlineData("phase.paused", "Tạm dừng phase")]
    [InlineData("phase.resumed", "Tiếp tục phase")]
    [InlineData("phase.extended", "Gia hạn phase")]
    [InlineData("phase.shifted", "Lùi ngày bắt đầu")]
    public void ADR005_Labels_of_the_new_actions(string action, string label) => Assert.Equal(label, PhaseAudit.Label(action));

    // @BR-f10-chuyen-phase-017 @ADR-f10-chuyen-phase-001: chương trình có phase Tạm dừng → phát hành phase bắt đầu hôm nay bị 409
    // phase.running_exists nêu phase đang tạm dừng (kiểm TRƯỚC chồng ngày); phát hành bắt đầu sau ngày kết thúc dự kiến → Đã lên lịch
    [Fact]
    public async Task BR017_Publishing_while_a_phase_is_paused()
    {
        var today = D(12, 4);
        var (coach, coachId) = PlanFakes.CurrentCoach();
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        students.Students.Add(student);
        var phases = new FakePhaseRepository();
        var programId = Guid.NewGuid();
        var phase2 = PlanFakes.PublishablePhase(coachId, programId, student.Id, D(11, 10), name: "Phase 2");
        phase2.Publish(D(11, 10), programHasRunning: false, startToday: false);
        phase2.Pause(D(12, 1));
        var startingToday = PlanFakes.PublishablePhase(coachId, programId, student.Id, today, name: "Phase 3");
        var later = PlanFakes.PublishablePhase(coachId, programId, student.Id, D(12, 20), name: "Phase 4");
        phases.InProgram.AddRange([phase2, startingToday, later]);
        phases.Phases.AddRange([startingToday, later]);
        var audit = new FakeAuditLog();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new PublishPhaseHandler(coach, students, phases, new FakeExerciseRepository(), audit, new FakeClock(today), unitOfWork,
            new PhaseActivation(new FakeClock(today), unitOfWork, new FakeProgramRepository(), students, phases, audit));
        const string version = "AQ==";

        var rejected = await handler.HandleAsync(startingToday.Id, new PublishPhaseCommand(version, null));
        var scheduled = await handler.HandleAsync(later.Id, new PublishPhaseCommand(version, null));

        Assert.Equal(("phase.running_exists", ErrorKind.Conflict), (rejected.Error!.Code, rejected.Error.Kind));
        Assert.Equal("Phase Phase 2 đang tạm dừng. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.", rejected.Error.Message);
        Assert.Equal(PhaseStatus.Draft, startingToday.Status);
        Assert.True(scheduled.IsSuccess, scheduled.Error?.Code);
        Assert.Equal(("Scheduled", D(12, 20)), (scheduled.Value.Status, scheduled.Value.StartDate));
    }
}
