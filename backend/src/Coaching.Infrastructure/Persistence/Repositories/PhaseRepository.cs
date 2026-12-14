using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class PhaseRepository(AppDbContext db) : IPhaseRepository
{
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId. @ADR-f05b-thuc-don-chi-tieu-013: buổi→bài và bữa nạp bằng split query (tránh tích
    // Descartes giữa các nhánh — NFR-f05b-thuc-don-chi-tieu-001); Task 2 thêm món; Task 4/5 thêm thực đơn gốc, thực phẩm bổ sung
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default)
    {
        Forget(id); // @ADR-f05c-nhan-ban-phase-006: nạp lại = dựng đồ thị mới từ DB, không dùng lại entity đang track
        return db.Phases
            .Include(p => p.Sessions).ThenInclude(s => s.Exercises)
            .Include(p => p.Meals).ThenInclude(m => m.Items)
            // @ADR-f05b-thuc-don-chi-tieu-013: bữa gốc → món gốc, truy vấn tách riêng
            .Include(p => p.OriginalMeals).ThenInclude(m => m.Items)
            .Include(p => p.Supplements) // @ADR-f05b-thuc-don-chi-tieu-013
            .Include(p => p.Versions) // @ADR-f06b-phien-ban-giao-an-004
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);
    }

    public async Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        var phase = await GetAsync(id, coachId, ct);
        if (phase is not null)
        {
            var entry = db.Entry(phase);
            entry.Property(p => p.Version).OriginalValue = expectedVersion; // @BR-f05a-phase-buoi-tap-029
            // @BR-f05a-phase-buoi-tap-029 @ADR-f05a-phase-buoi-tap-003: luôn ghi dòng Phases (kể cả khi chỉ buổi/bài đổi hoặc
            // không đổi gì) → UPDATE … WHERE Version = version lúc mở luôn chạy, rowversion luôn tăng
            entry.Property(p => p.Name).IsModified = true;
        }
        return phase;
    }

    // @ADR-f05c-nhan-ban-phase-006: một cột, không track, lọc CoachId (NFR-f05c-nhan-ban-phase-003)
    public async Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Id == id && p.CoachId == coachId)
            .Select(p => p.Version)
            .SingleOrDefaultAsync(ct);

    // @ADR-f06b-phien-ban-giao-an-003: một cột, không track, lọc CoachId (NFR-f06b-phien-ban-giao-an-003)
    public async Task<Guid?> GetProgramIdAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Id == id && p.CoachId == coachId)
            .Select(p => (Guid?)p.ProgramId)
            .SingleOrDefaultAsync(ct);

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-006: phase đang được track trong DbContext này (đã nạp trước đó) thì bỏ theo dõi cả đồ thị — identity
    /// resolution của EF giữ nguyên giá trị cũ của entity đang track khi truy vấn lại, nên nạp lại nguồn (Version vừa đổi) sẽ ra bản lẫn
    /// cũ/mới. Mỗi request khác (lưu, xoá, đọc) chỉ nạp một lần → no-op.
    /// </summary>
    private void Forget(Guid id)
    {
        var phase = db.ChangeTracker.Entries<Phase>().Select(e => e.Entity).FirstOrDefault(p => p.Id == id);
        if (phase is null)
            return;

        IEnumerable<object> graph =
        [
            .. phase.Sessions.SelectMany(s => s.Exercises), .. phase.Sessions,
            .. phase.Meals.SelectMany(m => m.Items), .. phase.Meals,
            .. phase.OriginalMeals.SelectMany(m => m.Items), .. phase.OriginalMeals,
            .. phase.Versions, .. phase.Pauses,
            .. phase.Supplements, phase,
        ];
        foreach (var entity in graph)
            db.Entry(entity).State = EntityState.Detached;
    }

    // @BR-f05a-phase-buoi-tap-001: mọi phase của học viên, theo index (StudentId, StartDate); danh sách không cần buổi
    public async Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);

    // @ADR-f13-tien-do-hoc-vien-007: projection trên bảng PhaseVersions sẵn có (FK PhaseId), không chọn cột Content JSON — NFR-f13-tien-do-hoc-vien-004
    public async Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default)
    {
        if (phaseIds.Count == 0)
            return [];
        return await db.Set<PhaseVersion>().AsNoTracking()
            .Where(v => phaseIds.Contains(v.PhaseId))
            .Select(v => new PhaseVersionInfo(v.PhaseId, v.Number, v.EffectiveDate, v.Changes, v.Status, v.CreatedAt))
            .ToListAsync(ct);
    }

    // NFR-f13-tien-do-hoc-vien-004: buổi (không bài) + phiên bản + khoảng dừng (AutoInclude) cho mọi phase trong một lần split query, không track
    public async Task<IReadOnlyList<Phase>> ListForProgressAsync(IReadOnlyCollection<Guid> ids, Guid coachId, CancellationToken ct = default)
    {
        if (ids.Count == 0)
            return [];
        return await db.Phases.AsNoTracking()
            .Include(p => p.Sessions)
            .Include(p => p.Versions)
            .AsSplitQuery()
            .Where(p => ids.Contains(p.Id) && p.CoachId == coachId)
            .ToListAsync(ct);
    }

    // @ADR-f05c-nhan-ban-phase-004 @BR-f05c-nhan-ban-phase-001: 1 SELECT chỉ-đọc trên dòng Phases của coach (không Include con —
    // NFR-f05c-nhan-ban-phase-002); NFR-f05c-nhan-ban-phase-003: lọc CoachId nên phase của coach khác không bao giờ ra
    public async Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.CoachId == coachId)
            .ToListAsync(ct);

    // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @ADR-f05a-phase-buoi-tap-007: theo index (ProgramId, StartDate)
    public async Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId,
        CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.ProgramId == programId && p.Id != exceptPhaseId
                && (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running || p.Status == PhaseStatus.Paused)) // @ADR-f10-chuyen-phase-001
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToListAsync(ct);

    // @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: khoá dòng Programs tới hết transaction — thao tác vòng đời thứ hai
    // của cùng chương trình chờ ở đây rồi mới đọc các phase khác
    public async Task LockProgramAsync(Guid programId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "LockProgramAsync phải chạy trong transaction (IUnitOfWork.ExecuteInTransactionAsync).");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT [Id] FROM [Programs] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {programId}", ct);
    }

    // @ADR-f06a-phat-hanh-vong-doi-003: chỉ dòng Phases (không Include con), tracked để đổi trạng thái; phase đang track (vd. phase vừa
    // GetForUpdateAsync) giữ nguyên instance (identity resolution)
    public async Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default) =>
        await db.Phases
            .Where(p => p.ProgramId == programId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToListAsync(ct);

    // @BR-f05a-phase-buoi-tap-033 @ADR-f05a-phase-buoi-tap-006: EXISTS theo index (ExerciseId) của SessionExercises
    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) =>
        db.Set<SessionExercise>().AnyAsync(e => e.ExerciseId == exerciseId, ct);

    // @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: hai EXISTS theo IX_PhaseMealItems_FoodId và
    // IX_PhaseOriginalMealItems_FoodId
    public async Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default) =>
        await db.Set<MealItem>().AnyAsync(i => i.FoodId == foodId, ct)
        || await db.Set<OriginalMealItem>().AnyAsync(i => i.FoodId == foodId, ct);

    // @ADR-f06a-phat-hanh-vong-doi-005: một SELECT DISTINCT theo IX_Phases_Status_StartDate (INCLUDE ProgramId), không lọc coach
    public async Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today)
            .Select(p => p.ProgramId)
            .Distinct()
            .ToListAsync(ct);

    // @ADR-f06b-phien-ban-giao-an-003: theo IX_PhaseVersions_Status_EffectiveDate (INCLUDE PhaseId), không lọc coach
    public async Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Status == PhaseStatus.Running
                && p.Versions.Any(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today))
            .Select(p => p.ProgramId)
            .Distinct()
            .ToListAsync(ct);

    public Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default) =>
        db.Set<PhaseVersion>().AnyAsync(v => v.PhaseId == phaseId && v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today, ct);

    // @ADR-f06b-phien-ban-giao-an-001: phần đã nạp bằng Include (IsLoaded) bỏ qua — không nạp đè thay đổi chưa lưu
    public async Task LoadContentAsync(Phase phase, CancellationToken ct = default)
    {
        var entry = db.Entry(phase);
        var sessions = entry.Collection(p => p.Sessions);
        if (!sessions.IsLoaded)
        {
            await sessions.Query().Include(s => s.Exercises).LoadAsync(ct);
            sessions.IsLoaded = true;
        }
        var meals = entry.Collection(p => p.Meals);
        if (!meals.IsLoaded)
        {
            await meals.Query().Include(m => m.Items).LoadAsync(ct);
            meals.IsLoaded = true;
        }
        var originals = entry.Collection(p => p.OriginalMeals);
        if (!originals.IsLoaded)
        {
            await originals.Query().Include(m => m.Items).LoadAsync(ct);
            originals.IsLoaded = true;
        }
        var supplements = entry.Collection(p => p.Supplements);
        if (!supplements.IsLoaded)
            await supplements.LoadAsync(ct);
        var versions = entry.Collection(p => p.Versions);
        if (!versions.IsLoaded)
            await versions.LoadAsync(ct);
    }

    public void Add(Phase p) => db.Phases.Add(p);

    // buổi tập xoá theo (cascade trong model + FK DB)
    public void Remove(Phase p) => db.Phases.Remove(p);
}
