using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Application.Tests.Plans;

/// <summary>F06b: dựng handler phiên bản với fake dùng chung (constructor PhaseVersionGate chỉ sửa ở đây).</summary>
internal sealed class VersionHandlers
{
    /// <summary>Giờ trong ngày khác 00:00 để bắt lỗi quên truyền thời điểm (CreatedAt = đồng hồ hệ thống).</summary>
    public static readonly TimeOnly Morning = new(10, 40);

    public (CurrentCoach Coach, Guid CoachId) Coach { get; } = PlanFakes.CurrentCoach();

    public FakePhaseRepository Phases { get; } = new();

    public FakeStudentRepository Students { get; } = new();

    public FakeAuditLog Audit { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public PhaseActivation Activation(DateOnly today) =>
        new(new FakeClock(today, Morning), UnitOfWork, new FakeProgramRepository(), Students, Phases, Audit);

    public PhaseVersionGate Gate(DateOnly today) => new(Students, Phases, Activation(today), new FakeClock(today, Morning), UnitOfWork);

    public PhaseContentWriter Writer() => new(new FakeExerciseRepository(), new FakeCategoryRepository(), new FakeFoodRepository());

    public CreatePhaseVersionHandler Create(DateOnly today) =>
        new(Coach.Coach, Gate(today), Writer(), Audit, new FakeClock(today, Morning), UnitOfWork);

    public UpdatePhaseVersionHandler Update(DateOnly today) =>
        new(Coach.Coach, Gate(today), Writer(), Audit, new FakeClock(today, Morning), UnitOfWork);

    public CancelPhaseVersionHandler Cancel(DateOnly today) =>
        new(Coach.Coach, Gate(today), Audit, new FakeClock(today, Morning), UnitOfWork);
}
