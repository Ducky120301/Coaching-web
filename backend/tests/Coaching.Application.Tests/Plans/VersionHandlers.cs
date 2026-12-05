using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Application.Tests.Plans;

/// <summary>F06b: dựng handler phiên bản với fake dùng chung (Task 4 đổi constructor PhaseVersionGate — chỉ sửa ở đây).</summary>
internal sealed class VersionHandlers
{
    /// <summary>Giờ trong ngày khác 00:00 để bắt lỗi quên truyền thời điểm (CreatedAt = đồng hồ hệ thống).</summary>
    public static readonly TimeOnly Morning = new(10, 40);

    public (CurrentCoach Coach, Guid CoachId) Coach { get; } = PlanFakes.CurrentCoach();

    public FakePhaseRepository Phases { get; } = new();

    public FakeStudentRepository Students { get; } = new();

    public FakeAuditLog Audit { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public PhaseVersionGate Gate(DateOnly today) => new(Students, Phases);

    public PhaseContentWriter Writer() => new(new FakeExerciseRepository(), new FakeCategoryRepository(), new FakeFoodRepository());

    public CreatePhaseVersionHandler Create(DateOnly today) =>
        new(Coach.Coach, Gate(today), Writer(), Audit, new FakeClock(today, Morning), UnitOfWork);
}
