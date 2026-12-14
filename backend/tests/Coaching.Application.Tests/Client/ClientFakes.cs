using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Tests.Plans;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>Nhật ký / dời buổi trong bộ nhớ (ITrackingRepository chỉ đọc).</summary>
internal sealed class FakeTrackingRepository : ITrackingRepository
{
    public List<SessionLog> Logs { get; } = [];

    public List<SessionMove> Moves { get; } = [];

    /// <summary>Gọi với số lần ListLogsAsync đã chạy (1 = lần đầu) TRƯỚC khi trả — để dựng nhật ký chỉ xuất hiện ở lần đọc sau.</summary>
    public Action<int>? OnListLogs { get; set; }

    private int _listLogsCalls;

    public Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default)
    {
        OnListLogs?.Invoke(++_listLogsCalls);
        return Task.FromResult<IReadOnlyList<SessionLog>>(Logs.Where(l => phaseIds.Contains(l.PhaseId)).OrderBy(l => l.Date).ToList());
    }

    public Task<IReadOnlyList<SessionLog>> ListLogsWithExercisesAsync(Guid phaseId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionLog>>(Logs.Where(l => l.PhaseId == phaseId && l.Date >= from && l.Date <= to).OrderBy(l => l.Date).ToList());

    public Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CheckIn>>([]);

    public Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionMove>>(Moves.Where(m => phaseIds.Contains(m.PhaseId)).ToList());

    public Task<IReadOnlyList<ReviewEvent>> ListReviewEventsAsync(Guid studentId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReviewEvent>>([]);
}

/// <summary>
/// Học viên "Phạm Hoàng Quân" của một coach, chương trình của học viên, phase trong bộ nhớ (LifecyclePhaseRepository — phase dựng bằng method
/// nghiệp vụ: một buổi Push thứ Hai, bài Bench press 3 sets 8–10). <see cref="Reader"/> dựng StudentPlanReader với đồng hồ giả.
/// </summary>
internal sealed class ClientFixture
{
    public ClientFixture()
    {
        var (_, coachId) = PlanFakes.CurrentCoach();
        CoachId = coachId;
        Student = PlanFakes.Student(coachId, "Phạm Hoàng Quân");
        Students.Students.Add(Student);
        Program = Program.Create(coachId, Student.Id);
        Programs.Programs.Add(Program);
    }

    public LifecyclePhaseRepository Phases { get; } = new();

    public FakeStudentRepository Students { get; } = new();

    public FakeProgramRepository Programs { get; } = new();

    public FakeTrackingRepository Tracking { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public Guid CoachId { get; }

    public Student Student { get; }

    public Program Program { get; }

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public Phase Add(Phase phase)
    {
        Phases.Program.Add(phase);
        return phase;
    }

    public StudentPlanReader Reader(DateOnly today, bool anonymous = false, Guid? userId = null)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, UnitOfWork, Programs, Students, Phases, new FakeAuditLog());
        return new StudentPlanReader(new FakeCurrentUser(anonymous ? null : userId ?? Student.UserId), Students, Phases, Tracking, activation, clock);
    }
}

/// <summary>
/// NFR-f12-nhat-ky-checkin-004: unit of work giả mô phỏng hai thiết bị cùng tạo — <see cref="Collisions"/> lần SaveChanges đầu chạy
/// <see cref="OnCollision"/> (request kia vừa ghi; bản của lệnh này bị rollback) rồi ném <see cref="UniqueConstraintException"/>.
/// </summary>
internal sealed class CollidingUnitOfWork : IUnitOfWork
{
    public int Collisions { get; set; } = 1;

    public Action? OnCollision { get; set; }

    public int SaveCount { get; private set; }

    public int Attempts { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (Attempts++ < Collisions)
        {
            OnCollision?.Invoke();
            throw new UniqueConstraintException(new InvalidOperationException("2601"));
        }
        SaveCount++;
        return Task.FromResult(1);
    }

    public Task<Result<T>> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default) => operation(cancellationToken);
}
