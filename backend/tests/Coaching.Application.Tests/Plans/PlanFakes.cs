using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

/// <summary>
/// Kho phase giả (F05c Task 4, Task 5 mở rộng). Lần nạp thứ k (<see cref="GetAsync"/>) trả <see cref="Phases"/>[k-1] (hết danh sách → phần
/// tử cuối) — không so Id vì Domain không cho đặt Id; phase của coach khác → null. <see cref="Versions"/>: kết quả lần lượt của
/// <see cref="GetVersionAsync"/> (hết → <c>[]</c> = Version rỗng của phase dựng bằng CreateDraft).
/// </summary>
internal sealed class FakePhaseRepository : IPhaseRepository
{
    public List<Phase> Phases { get; } = [];

    public Queue<byte[]?> Versions { get; } = new();

    // F06b: phase trong bộ nhớ đã đủ nội dung
    public Task LoadContentAsync(Phase phase, CancellationToken ct = default) => Task.CompletedTask;

    public List<Phase> Added { get; } = [];

    /// <summary>Phase Đã lên lịch / Đang chạy của chương trình đích (cho PhaseOverlap); mặc định rỗng.</summary>
    public List<Phase> Published { get; } = [];

    public int GetCalls { get; private set; }

    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default)
    {
        GetCalls++;
        var phase = Phases.Count == 0 ? null : Phases[Math.Min(GetCalls, Phases.Count) - 1];
        return Task.FromResult(phase is not null && phase.CoachId == coachId ? phase : null);
    }

    // F06b I1: không tăng GetCalls (GetAsync đếm lần nạp phase)
    public Task<Guid?> GetProgramIdAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult(Phases.FirstOrDefault(p => p.Id == id && p.CoachId == coachId)?.ProgramId);

    public Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<byte[]?>(Versions.Count > 0 ? Versions.Dequeue() : []);

    public Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Published.Where(p => p.ProgramId == programId && p.Id != exceptPhaseId).ToList());

    public Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default) =>
        Task.FromResult(Phases.Any(p => p.Id == phaseId && p.HasDueVersion(today)));

    public void Add(Phase p) => Added.Add(p);

    // @ADR-f05c-nhan-ban-phase-004: như PhaseRepository — chỉ phase của coach, không sắp (handler sắp)
    public Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Added.Where(p => p.CoachId == coachId).ToList());

    /// <summary>F06a: như <see cref="GetAsync"/>; ghi version client gửi vào <see cref="ExpectedVersions"/>.</summary>
    public async Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        ExpectedVersions.Add(expectedVersion);
        return await GetAsync(id, coachId, ct);
    }

    public List<byte[]> ExpectedVersions { get; } = [];

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-003: mọi phase của chương trình (mọi trạng thái) cho ListInProgramForUpdateAsync.</summary>
    public List<Phase> InProgram { get; } = [];

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-003: chương trình đã bị khoá (theo thứ tự gọi).</summary>
    public List<Guid> Locks { get; } = [];

    public Task LockProgramAsync(Guid programId, CancellationToken ct = default)
    {
        Locks.Add(programId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(InProgram
            .Where(p => p.ProgramId == programId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToList());

    public Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PhaseVersionInfo>>([]);

    public Task<IReadOnlyList<Phase>> ListForProgressAsync(IReadOnlyCollection<Guid> ids, Guid coachId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default) => throw new NotImplementedException();

    public void Remove(Phase p) => throw new NotImplementedException();
}

/// <summary>Học viên giả: <see cref="Students"/> cho GetAsync (lọc coach), <see cref="Summaries"/> cho ListAsync (Task 5).</summary>
internal sealed class FakeStudentRepository : IStudentRepository
{
    public List<Student> Students { get; } = [];

    public List<StudentSummary> Summaries { get; } = [];

    public Task<Student?> GetAsync(Guid id, Guid coachId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Students.SingleOrDefault(s => s.Id == id && s.CoachId == coachId));

    public Task<IReadOnlyList<StudentSummary>> ListAsync(Guid coachId, string normalizedQuery,
        CancellationToken cancellationToken = default) =>
        normalizedQuery.Length == 0
            ? Task.FromResult<IReadOnlyList<StudentSummary>>(Summaries.ToList())
            : throw new NotSupportedException("SearchPhasesHandler chỉ gọi ListAsync với từ khoá rỗng.");

    /// <summary>Bỏ qua phiên bản (xung đột phiên bản kiểm ở integration test).</summary>
    public Task<Student?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken cancellationToken = default) =>
        GetAsync(id, coachId, cancellationToken);

    public Task<Student?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Students.SingleOrDefault(s => s.UserId == userId));

    public Task<Student?> GetTrackedByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public void Add(Student student) => throw new NotImplementedException();
}

internal sealed class FakeProgramRepository : IProgramRepository
{
    public List<Program> Programs { get; } = [];

    public Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult(Programs.SingleOrDefault(p => p.StudentId == studentId && p.CoachId == coachId));

    public Task<Program?> GetAsync(Guid programId, CancellationToken ct = default) =>
        Task.FromResult(Programs.SingleOrDefault(p => p.Id == programId));

    public void Add(Program p) => Programs.Add(p);
}

internal sealed class FakeCoachRepository(params Coach[] coaches) : ICoachRepository
{
    private readonly List<Coach> _coaches = [.. coaches];

    public Task<Coach?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_coaches.SingleOrDefault(c => c.UserId == userId));

    public void Add(Coach coach) => _coaches.Add(coach);
}

internal sealed class FakeCurrentUser(Guid? userId) : ICurrentUser
{
    public bool IsAuthenticated => userId is not null;
    public Guid? UserId => userId;
    public string? Email => null;
    public string? FullName => null;
    public bool IsInRole(string role) => false;
}

/// <summary>Đếm số lần SaveChanges; <see cref="Throw"/> khác null → ném lỗi đó thay vì lưu (ép lỗi FK 547…).</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Exception? Throw { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (Throw is not null)
            throw Throw;
        SaveCount++;
        return Task.FromResult(1);
    }

    /// <summary>F06a: số lần mở transaction (lệnh vòng đời luôn chạy trong transaction — ADR-f06a-phat-hanh-vong-doi-003).</summary>
    public int Transactions { get; private set; }

    public Task<Result<T>> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        Transactions++;
        return operation(cancellationToken);
    }
}

/// <summary>@ADR-f06a-phat-hanh-vong-doi-007: audit giả — <see cref="FakeAuditEntry.System"/> = ghi bằng RecordSystem (actor null).</summary>
internal sealed class FakeAuditLog : IAuditLog
{
    public List<FakeAuditEntry> Entries { get; } = [];

    public void Record(string action, string entityType, string entityId, string? details = null) =>
        Entries.Add(new FakeAuditEntry(action, entityType, entityId, details, false));

    public void RecordSystem(string action, string entityType, string entityId, string? details = null) =>
        Entries.Add(new FakeAuditEntry(action, entityType, entityId, details, true));
}

internal sealed record FakeAuditEntry(string Action, string EntityType, string EntityId, string? Details, bool System);

/// <summary>NFR-f06a-phat-hanh-vong-doi-004: đồng hồ giả — "hôm nay" theo giờ VN, bây giờ = 00:00 giờ VN của ngày đó (hoặc giờ <c>at</c> nếu truyền).</summary>
internal sealed class FakeClock(DateOnly today, TimeOnly? at = null) : IClock
{
    public DateTimeOffset VietnamNow { get; } = new(today.ToDateTime(at ?? TimeOnly.MinValue), TimeSpan.FromHours(7));

    public DateTimeOffset UtcNow => VietnamNow.ToUniversalTime();

    public DateOnly Today => today;

    public DateTimeOffset ToVietnamTime(DateTimeOffset instant) => instant.ToOffset(TimeSpan.FromHours(7));
}

/// <summary>@ADR-f06a-phat-hanh-vong-doi-006: thư viện bài giả — chỉ ListByIdsAsync (kể cả bài ẩn, lọc coach) như ExerciseRepository.</summary>
internal sealed class FakeExerciseRepository : IExerciseRepository
{
    public List<Exercise> Exercises { get; } = [];

    public Task<IReadOnlyList<Exercise>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Exercise>>(Exercises.Where(e => e.CoachId == coachId && ids.Contains(e.Id)).ToList());

    // F15: như ExerciseRepository.ListAllAsync — mọi bài của coach, kể cả bài ẩn
    public Task<IReadOnlyList<Exercise>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Exercise>>(Exercises.Where(e => e.CoachId == coachId).ToList());

    public Task<Exercise?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<Exercise?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<Exercise?> FindByKeyAsync(Guid coachId, string nameKey, Guid equipmentId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<ExerciseListRow>> ListAsync(Guid coachId, ExerciseFilter filter, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public void Add(Exercise e) => throw new NotImplementedException();

    public void Remove(Exercise e) => throw new NotImplementedException();
}

/// <summary>@ADR-f06b-phien-ban-giao-an-005: danh mục bài giả cho PhaseContentWriter — chỉ ListAsync (mọi mục, không lọc).</summary>
internal sealed class FakeCategoryRepository : IExerciseCategoryRepository
{
    public List<ExerciseCategory> Categories { get; } = [];

    public Task<IReadOnlyList<ExerciseCategory>> ListAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ExerciseCategory>>(Categories.ToList());

    public Task<ExerciseCategory?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> ExistsAsync(Guid coachId, CategoryKind kind, string nameKey, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public void Add(ExerciseCategory c) => throw new NotImplementedException();
}

/// <summary>@ADR-f06b-phien-ban-giao-an-005: thư viện thực phẩm giả cho PhaseContentWriter — chỉ ListByIdsAsync (theo Id).</summary>
internal sealed class FakeFoodRepository : IFoodRepository
{
    public List<Food> Foods { get; } = [];

    public Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Food>>(Foods.Where(f => ids.Contains(f.Id)).ToList());

    // F15: như FoodRepository.ListAllAsync — mọi thực phẩm của coach, kể cả đang ẩn
    public Task<IReadOnlyList<Food>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Food>>(Foods.Where(f => f.CoachId == coachId).ToList());

    public Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<IReadOnlyList<Food>> ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public void Add(Food f) => throw new NotImplementedException();

    public void Remove(Food f) => throw new NotImplementedException();
}

internal static class PlanFakes
{
    /// <summary>Coach đang đăng nhập (seed giả) — trả kèm Id coach để dựng học viên / phase của coach đó.</summary>
    public static (CurrentCoach Coach, Guid CoachId) CurrentCoach()
    {
        var userId = Guid.NewGuid();
        var coach = Coach.Create(userId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
        return (new CurrentCoach(new FakeCoachRepository(coach), new FakeCurrentUser(userId)), coach.Id);
    }

    public static Student Student(Guid coachId, string fullName = "Phạm Hoàng Quân") =>
        Coaching.Domain.Students.Student.Create(coachId, Guid.NewGuid(), fullName,
            Email.Create($"s{Guid.NewGuid():N}@test.local"), DateTimeOffset.UnixEpoch);

    public static Phase Phase(Guid coachId, string name = "PPL + Upper") =>
        Coaching.Domain.Plans.Phase.CreateDraft(Guid.NewGuid(), coachId, Guid.NewGuid(),
            new PhaseInfo(name, new DateOnly(2026, 11, 10), 4, 4, null, null));

    /// <summary>
    /// F06a: phase Nháp đủ điều kiện phát hành trong chương trình <paramref name="programId"/> — 5 buổi/tuần Push(T2) Pull(T3) Upper(T5)
    /// Legs(T6) Lower(T7), mỗi buổi 1 bài (bài thư viện Id mới, bản chụp có video).
    /// </summary>
    public static Phase PublishablePhase(Guid coachId, Guid programId, Guid studentId, DateOnly start, int weeks = 4,
        string name = "Phase 3")
    {
        var phase = Coaching.Domain.Plans.Phase.CreateDraft(programId, coachId, studentId,
            new PhaseInfo(name, start, weeks, 5, "Recomp · giảm mỡ, tăng cơ", null));
        var snapshot = new ExerciseSnapshot("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=fake");
        (string Name, int Weekday)[] sessions = [("Push", 0), ("Pull", 1), ("Upper", 3), ("Legs", 4), ("Lower", 5)];
        phase.ReplaceSessions(
            sessions.Select(s => new SessionDraft(null, s.Name, null, null, null, null, s.Weekday,
                [new SessionExerciseDraft(null, Guid.NewGuid(), null, null, null, null, null, null)])).ToList(),
            _ => snapshot, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>@BR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-018: đổi trạng thái coaching của học viên giả.</summary>
    public static Student WithCoaching(Student student, CoachingStatus status)
    {
        student.ChangeCoachingStatus(status, "Kiểm thử vòng đời phase", Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        return student;
    }
}
