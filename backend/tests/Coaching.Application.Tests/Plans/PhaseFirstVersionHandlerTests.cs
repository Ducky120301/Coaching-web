using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseFirstVersionHandlerTests
{
    private const string AnyVersion = "AQ==";

    // Giờ hiện tại khác 00:00 để khác fallback StartOfDay(today) của Domain khi quên truyền now
    private static readonly TimeOnly Morning = new(10, 40);

    // @BR-f06b-phien-ban-giao-an-021: phát hành chạy ngay → Bản 1 do coach đang đăng nhập, thời điểm = đồng hồ hệ thống
    [Fact]
    public async Task BR021_Publish_records_version_1_by_the_coach()
    {
        var (currentCoach, coachId) = PlanFakes.CurrentCoach();
        var coach = (await currentCoach.GetAsync())!;
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var phases = new FakePhaseRepository();
        var unitOfWork = new FakeUnitOfWork();
        var audit = new FakeAuditLog();
        var clock = new FakeClock(new DateOnly(2026, 11, 23), Morning);
        var phase = PlanFakes.PublishablePhase(coachId, Guid.NewGuid(), student.Id, new DateOnly(2026, 11, 10));
        phases.Phases.Add(phase);
        phases.InProgram.Add(phase);
        var handler = new PublishPhaseHandler(currentCoach, students, phases, new FakeExerciseRepository(), audit, clock, unitOfWork,
            new PhaseActivation(clock, unitOfWork, new FakeProgramRepository(), students, phases, audit));

        var result = await handler.HandleAsync(phase.Id, new PublishPhaseCommand(AnyVersion, null));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var v1 = Assert.Single(phase.Versions);
        Assert.Equal((coach.UserId, clock.UtcNow, new DateOnly(2026, 11, 10)), (v1.CreatedByUserId!.Value, v1.CreatedAt, v1.EffectiveDate));
    }

    // @BR-f06b-phien-ban-giao-an-021 @ADR-f06b-phien-ban-giao-an-001: tự chạy nạp trọn nội dung phase rồi mới sinh Bản 1 (Hệ thống)
    [Fact]
    public async Task BR021_Activation_loads_content_then_records_version_1_as_system()
    {
        var coachId = Guid.NewGuid();
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var program = Program.Create(coachId, student.Id);
        var programs = new FakeProgramRepository();
        programs.Programs.Add(program);
        var phases = new LifecyclePhaseRepository();
        var phase3 = LifecyclePhases.Scheduled(program, "Phase 3", new DateOnly(2026, 12, 8));
        phases.Program.Add(phase3);
        var clock = new FakeClock(new DateOnly(2026, 12, 8), Morning);
        var activation = new PhaseActivation(clock, new FakeUnitOfWork(), programs, students, phases, new FakeAuditLog());

        Assert.True(await activation.RunAsync(program.Id));

        Assert.Contains(phase3.Id, phases.Loaded);
        var v1 = Assert.Single(phase3.Versions);
        // người tạo null = Hệ thống; thời điểm = đồng hồ hệ thống 10:40 (khác 00:00 nên bắt lỗi quên truyền now / actorUserId)
        Assert.Equal((new DateOnly(2026, 12, 8), (Guid?)null, clock.UtcNow), (v1.EffectiveDate, v1.CreatedByUserId, v1.CreatedAt));
    }

    // @BR-f06b-phien-ban-giao-an-021: kết thúc phase + phase kế tiếp giữ ngày hẹn → Bản 1 của phase kế tiếp hiệu lực ngày hẹn, do coach
    [Fact]
    public async Task BR021_Ending_gives_the_next_phase_version_1_from_its_scheduled_date()
    {
        var (currentCoach, coachId) = PlanFakes.CurrentCoach();
        var coach = (await currentCoach.GetAsync())!;
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var program = Program.Create(coachId, student.Id);
        var phases = new LifecyclePhaseRepository();
        var phase2 = LifecyclePhases.Running(program, "Phase 2", new DateOnly(2026, 11, 10));
        var phase3 = LifecyclePhases.Scheduled(program, "Phase 3", new DateOnly(2026, 12, 8));
        phases.Program.AddRange([phase2, phase3]);

        var clock = new FakeClock(new DateOnly(2026, 12, 10), Morning);
        var result = await new EndPhaseHandler(currentCoach, students, phases, new FakeUnitOfWork(), new FakeAuditLog(), clock)
            .HandleAsync(phase2.Id, new EndPhaseCommand(AnyVersion, EndPhaseHandler.NextStartScheduled, Conclusion: "Hoàn thành phase"));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Contains(phase3.Id, phases.Loaded);
        var v1 = Assert.Single(phase3.Versions);
        Assert.Equal((new DateOnly(2026, 12, 8), (Guid?)coach.UserId, clock.UtcNow), (v1.EffectiveDate, v1.CreatedByUserId, v1.CreatedAt));
    }
}
