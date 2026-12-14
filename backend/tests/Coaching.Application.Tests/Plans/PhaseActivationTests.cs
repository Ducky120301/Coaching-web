using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

// Đồng hồ và audit giả dùng FakeClock / FakeAuditLog của PlanFakes (Task 1) — KHÔNG khai báo fake riêng (một bộ fake cho cả F06a).

/// <summary>
/// Kho phase của MỘT chương trình (<see cref="Program"/>): Get…/ListInProgramForUpdateAsync trả đúng các object trong danh sách
/// (giống identity resolution của EF — thay đổi trong bộ nhớ thấy ngay). <see cref="LockCalls"/> đếm số lần khoá chương trình.
/// </summary>
internal sealed class LifecyclePhaseRepository : IPhaseRepository
{
    public List<Phase> Program { get; } = [];

    public int LockCalls { get; private set; }

    /// <summary>F06b: Id phase đã gọi LoadContentAsync (phase trong bộ nhớ đã đủ nội dung — chỉ ghi lại).</summary>
    public List<Guid> Loaded { get; } = [];

    public Task LoadContentAsync(Phase phase, CancellationToken ct = default)
    {
        Loaded.Add(phase.Id);
        return Task.CompletedTask;
    }

    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult(Program.SingleOrDefault(p => p.Id == id && p.CoachId == coachId));

    public Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        GetAsync(id, coachId, ct);

    public Task<Guid?> GetProgramIdAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult(Program.SingleOrDefault(p => p.Id == id && p.CoachId == coachId)?.ProgramId);

    public Task LockProgramAsync(Guid programId, CancellationToken ct = default)
    {
        LockCalls++;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Program.Where(p => p.ProgramId == programId).ToList());

    public Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Program.Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ToList());

    public Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PhaseVersionInfo>>([]);

    public Task<IReadOnlyList<Phase>> ListForProgressAsync(IReadOnlyCollection<Guid> ids, Guid coachId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Program.Where(p => p.ProgramId == programId && p.Id != exceptPhaseId
            && p.Status is PhaseStatus.Scheduled or PhaseStatus.Running or PhaseStatus.Paused).ToList());

    public Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(Program.Where(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today)
            .Select(p => p.ProgramId).Distinct().ToList());

    public Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(Program.Where(p => p.HasDueVersion(today)).Select(p => p.ProgramId).Distinct().ToList());

    public Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default) =>
        Task.FromResult(Program.Any(p => p.Id == phaseId && p.HasDueVersion(today)));

    public Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default) => throw new NotImplementedException();

    public void Add(Phase p) => Program.Add(p);

    public void Remove(Phase p) => Program.Remove(p);
}

/// <summary>Phase đủ điều kiện phát hành (1 buổi thứ Hai, 1 bài) của chương trình <paramref name="program"/>, dựng bằng method nghiệp vụ.</summary>
internal static class LifecyclePhases
{
    private static readonly Guid BenchId = Guid.NewGuid();

    public static Phase Draft(Program program, string name, DateOnly start, int weeks = 4)
    {
        var phase = Phase.CreateDraft(program.Id, program.CoachId, program.StudentId, new PhaseInfo(name, start, weeks, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", "PUSH", null, null, null, 0,
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])],
            id => id == BenchId ? new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null) : null, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>Phát hành hôm trước ngày bắt đầu → Đã lên lịch (BR-014) với ngày hẹn = start (BR-013 cấm "vào ngày bắt đầu" khi còn phase chạy).</summary>
    public static Phase Scheduled(Program program, string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(program, name, start, weeks);
        phase.Publish(start.AddDays(-1), programHasRunning: false, startToday: false);
        return phase;
    }

    public static Phase Running(Program program, string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(program, name, start, weeks);
        phase.Publish(start, programHasRunning: false, startToday: false);
        return phase;
    }
}

public sealed class PhaseActivationTests
{
    private static readonly DateOnly Dec8 = new(2026, 12, 8);

    private readonly Guid _coachId = Guid.NewGuid();
    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Student _student;
    private readonly Program _program;

    public PhaseActivationTests()
    {
        _student = PlanFakes.Student(_coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(_coachId, _student.Id);
        _programs.Programs.Add(_program);
    }

    private PhaseActivation Activation(DateOnly today) =>
        new(new FakeClock(today), _unitOfWork, _programs, _students, _phases, _audit);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-007: tới ngày hẹn → Đang chạy, giữ ngày
    // hẹn, đúng một dòng "phase.activated" do Hệ thống, khoá chương trình rồi mới lưu
    [Fact]
    public async Task BR015_RunAsync_activates_the_due_phase_as_system()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));

        Assert.False(await Activation(Dec8.AddDays(-1)).RunAsync(_program.Id));
        Assert.Equal(PhaseStatus.Scheduled, phase3.Status);

        Assert.True(await Activation(Dec8).RunAsync(_program.Id));

        Assert.Equal((PhaseStatus.Running, Dec8), (phase3.Status, phase3.StartDate));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.activated", phase3.Id.ToString(), true), (entry.Action, entry.EntityId, entry.System));
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.Equal(2, _phases.LockCalls);
    }

    // NFR-f06a-phat-hanh-vong-doi-001: chạy lần hai (worker + đọc, hay worker lặp) → không còn phase đến hạn → không chuyển, không ghi
    [Fact]
    public async Task NFR001_Running_twice_activates_once()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        var activation = Activation(Dec8);

        Assert.True(await activation.RunAsync(_program.Id));
        Assert.False(await activation.RunAsync(_program.Id));

        Assert.Equal(PhaseStatus.Running, phase3.Status);
        Assert.Single(_audit.Entries);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f06a-phat-hanh-vong-doi-016 @BR-f06a-phat-hanh-vong-doi-017: phase chạy chặn mọi phase hẹn; không có phase chạy → chỉ phase
    // hẹn sớm nhất chạy
    [Fact]
    public async Task BR016_BR017_Running_blocks_and_only_the_earliest_runs()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", new DateOnly(2026, 11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));

        Assert.False(await Activation(Dec8).RunAsync(_program.Id));
        Assert.Equal((PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status));
        Assert.Empty(_audit.Entries);

        _phases.Program.Remove(phase2);
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", Dec8.AddDays(1)));

        Assert.True(await Activation(Dec8.AddDays(2)).RunAsync(_program.Id));
        Assert.Equal((PhaseStatus.Running, PhaseStatus.Scheduled), (phase3.Status, phase4.Status));
    }

    // @BR-f06a-phat-hanh-vong-doi-018: học viên đã kết thúc coaching → không tự chạy; tạm dừng → vẫn chạy
    [Theory]
    [InlineData(CoachingStatus.Ended, PhaseStatus.Scheduled)]
    [InlineData(CoachingStatus.Paused, PhaseStatus.Running)]
    public async Task BR018_Coaching_status_decides_whether_the_phase_runs(CoachingStatus coaching, PhaseStatus expected)
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        _student.ChangeCoachingStatus(coaching, "Kiểm thử", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        await Activation(Dec8).RunAsync(_program.Id);

        Assert.Equal(expected, phase3.Status);
        Assert.Equal(expected == PhaseStatus.Running ? 1 : 0, _audit.Entries.Count);
    }

    // @ADR-f06a-phat-hanh-vong-doi-004: lối vào (a) — áp lên danh sách đã nạp của lệnh gọi, KHÔNG tự khoá / lưu
    [Fact]
    public void ADR004_ActivateDue_works_on_loaded_phases_without_saving()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        var activation = Activation(Dec8);

        Assert.Null(activation.ActivateDue(_phases.Program, Dec8, CoachingStatus.Ended));
        Assert.Same(phase3, activation.ActivateDue(_phases.Program, Dec8, CoachingStatus.Active));

        Assert.Equal(PhaseStatus.Running, phase3.Status);
        Assert.Equal((0, 0), (_unitOfWork.SaveCount, _phases.LockCalls));
        Assert.True(Assert.Single(_audit.Entries).System);
    }

    // @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-002: lệnh khác vừa đưa một phase lên Running (UX_Phases_ProgramId_Running)
    // hoặc vừa lưu phase → lần tự chuyển này bỏ qua (false), không ném ra đường đọc / worker
    [Theory]
    [InlineData("unique")]
    [InlineData("rowversion")]
    public async Task ADR005_Write_conflicts_are_ignored(string conflict)
    {
        Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        _unitOfWork.Throw = conflict == "unique"
            ? new UniqueConstraintException(new InvalidOperationException("2601"))
            : new ConcurrencyConflictException(new InvalidOperationException("rowversion"));

        Assert.False(await Activation(Dec8).RunAsync(_program.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-005: chương trình không còn (worker quét xong thì bị xoá) → false, không khoá
    [Fact]
    public async Task ADR005_Missing_program_is_ignored()
    {
        Assert.False(await Activation(Dec8).RunAsync(Guid.NewGuid()));
        Assert.Equal(0, _phases.LockCalls);
    }
}
