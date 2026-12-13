using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-001: trạng thái nhật ký buổi (lưu chuỗi). Mọi trạng thái đều là "đã ghi" (spec OQ-02).</summary>
public enum SessionLogStatus
{
    Draft,
    Completed,
    Skipped,
}

/// <summary>Một set gửi vào nhật ký: bài thư viện (Id + tên chụp lúc ghi), kg ≥ 0, reps nguyên ≥ 0, được thiếu một trong hai.</summary>
public sealed record SetEntry(Guid ExerciseId, string ExerciseName, decimal? Kg, int? Reps);

/// <summary>
/// @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: nhật ký một buổi — gắn ngày tập thực tế (mỗi phase mỗi ngày tối đa một nhật ký,
/// UX_SessionLogs_PhaseId_Date), không gắn Id buổi (Id buổi đổi giữa các phiên bản). F08 chỉ đọc; F12 thêm lệnh ghi/sửa.
/// </summary>
public sealed class SessionLog : AggregateRoot<Guid>
{
    public const int SessionNameMaxLength = 100;

    private readonly List<SetLog> _sets = [];

    public const int MaxSetsPerExercise = 10;
    public const decimal MaxKg = 500m;
    public const int MaxReps = 100;

    private readonly List<ExerciseLog> _exercises = [];

    /// <summary>@ADR-f12-nhat-ky-checkin-001: ngày gốc của buổi (buổi dời: ngày trước khi dời); null = nhật ký F08 cũ.</summary>
    public DateOnly? OriginDate { get; private set; }

    public IReadOnlyList<ExerciseLog> Exercises => _exercises.OrderBy(e => e.Slot).ToList();

    /// <summary>@ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ không có bản chụp → học viên chỉ xem.</summary>
    public bool HasSnapshot => _exercises.Count > 0;

    /// <summary>
    /// @ADR-f12-nhat-ky-checkin-001 @BR-f12-nhat-ky-checkin-007: tạo nhật ký Lưu dở cho buổi <paramref name="content"/> (nội dung theo phiên bản ngày gốc —
    /// StudentSession.Content), chụp chỉ tiêu từng bài theo thứ tự (Slot 1…n). Kiểm "tạo được" ở TrainingLogPolicy.CheckStart (Task 3).
    /// </summary>
    public static SessionLog Start(Guid studentId, Guid phaseId, DateOnly date, DateOnly origin, SessionContent content, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        var log = Record(studentId, phaseId, date, content.Name, SessionLogStatus.Draft, [], at);
        log.OriginDate = origin;
        log._exercises.AddRange(content.Exercises.Select((e, i) => ExerciseLog.Snapshot(i + 1, e)));
        return log;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-014: chỉ bài có trong bản chụp.</summary>
    public ExerciseLog ExerciseAt(int slot) =>
        _exercises.FirstOrDefault(e => e.Slot == slot)
        ?? throw new DomainException("training_log.exercise_not_found", "Bài không có trong buổi này.");

    public IReadOnlyList<SetLog> SetsOf(ExerciseLog exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return _sets.Where(s => s.ExerciseLogId == exercise.Id).OrderBy(s => s.SetNumber).ToList();
    }

    /// <summary>
    /// @ADR-f12-nhat-ky-checkin-002 @BR-f12-nhat-ky-checkin-011: lưu một set theo khoá (bài, số set) — đã có thì sửa tại chỗ (lần lưu sau thắng), chưa có thì
    /// thêm. @BR-f12-nhat-ky-checkin-018 nhật ký vừa Start đã Lưu dở; @BR-f12-nhat-ky-checkin-021 (Task 2) buổi Bỏ buổi về Lưu dở.
    /// </summary>
    public void RecordSet(int slot, int setNumber, decimal? kg, int? reps, DateTimeOffset at)
    {
        var exercise = ExerciseAt(slot);
        // @BR-f12-nhat-ky-checkin-012
        if (setNumber < 1 || setNumber > MaxSetsPerExercise)
            throw new DomainException("set_log.too_many", "Mỗi bài tối đa 10 set.");
        // @BR-f12-nhat-ky-checkin-010
        if (reps is not { } repsValue)
            throw new DomainException("set_log.reps_required", "Nhập số reps của set.");
        // @BR-f12-nhat-ky-checkin-009
        if (repsValue < 0 || repsValue > MaxReps)
            throw new DomainException("set_log.reps_invalid", "Reps là số nguyên từ 0 đến 100.");
        // @BR-f12-nhat-ky-checkin-008
        if (kg is { } k && (k < 0m || k > MaxKg || decimal.Round(k, 2) != k))
            throw new DomainException("set_log.kg_invalid", "Kg là số từ 0 đến 500, tối đa 2 chữ số thập phân.");

        if (_sets.FirstOrDefault(s => s.ExerciseLogId == exercise.Id && s.SetNumber == setNumber) is { } existing)
            existing.Update(kg, repsValue);
        else
            _sets.Add(SetLog.ForExercise(exercise, setNumber, kg, repsValue));
        OnSetsChanged();
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-013: xoá set (gỡ khỏi _sets — EF xoá dòng); set không tồn tại → không làm gì.</summary>
    public void RemoveSet(int slot, int setNumber, DateTimeOffset at)
    {
        var exercise = ExerciseAt(slot);
        if (_sets.FirstOrDefault(s => s.ExerciseLogId == exercise.Id && s.SetNumber == setNumber) is not { } set)
            return;
        _sets.Remove(set);
        OnSetsChanged();
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-027: số bài có ít nhất một set / số bài trong bản chụp.</summary>
    public (int Logged, int Total) Progress => (_exercises.Count(e => _sets.Any(s => s.ExerciseLogId == e.Id)), _exercises.Count);

    /// <summary>@BR-f12-nhat-ky-checkin-015</summary>
    public void SetActualRir(int slot, ActualRir? rir, DateTimeOffset at)
    {
        ExerciseAt(slot).SetActualRir(rir);
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-016</summary>
    public void SetNote(int slot, string? note, DateTimeOffset at)
    {
        ExerciseAt(slot).SetNote(note);
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-019: cần ít nhất một set; được hoàn thành khi chưa ghi đủ bài. @BR-f12-nhat-ky-checkin-017: một trạng thái duy nhất.</summary>
    public void Complete(DateTimeOffset at)
    {
        if (_sets.Count == 0)
            throw new DomainException("session_log.no_sets", "Buổi chưa có set nào.");
        Status = SessionLogStatus.Completed;
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-020: bỏ buổi xoá set và RIR thực tế, giữ ghi chú.</summary>
    public void Skip(DateTimeOffset at)
    {
        _sets.Clear();
        foreach (var exercise in _exercises)
            exercise.ClearActualRir();
        Status = SessionLogStatus.Skipped;
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-024: đặt lại Lưu dở từ mọi trạng thái, giữ set.</summary>
    public void Reopen(DateTimeOffset at)
    {
        Status = SessionLogStatus.Draft;
        UpdatedAt = at;
    }

    private void OnSetsChanged()
    {
        // @BR-f12-nhat-ky-checkin-021: ghi set vào buổi đã bỏ → Lưu dở
        if (Status == SessionLogStatus.Skipped && _sets.Count > 0)
            Status = SessionLogStatus.Draft;
        // @BR-f12-nhat-ky-checkin-023 (@BR-f12-nhat-ky-checkin-022: còn set thì giữ Hoàn thành)
        if (Status == SessionLogStatus.Completed && _sets.Count == 0)
            Status = SessionLogStatus.Draft;
    }

    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public DateOnly Date { get; private set; }

    public string SessionName { get; private set; } = default!;

    public SessionLogStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm học viên ghi hoặc cập nhật nhật ký gần nhất.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<SetLog> Sets => _sets.OrderBy(s => s.Position).ToList();

    private SessionLog() { }

    private SessionLog(Guid id) : base(id) { }

    public static SessionLog Record(Guid studentId, Guid phaseId, DateOnly date, string? sessionName, SessionLogStatus status,
        IReadOnlyList<SetEntry> sets, DateTimeOffset at)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("session_log.owner_required", "Nhật ký buổi phải thuộc phase của một học viên.");
        var name = sessionName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > SessionNameMaxLength)
            throw new DomainException("session_log.name_invalid", $"Tên buổi bắt buộc, tối đa {SessionNameMaxLength} ký tự.");
        ArgumentNullException.ThrowIfNull(sets);

        // kiểm mọi set trước khi dựng nhật ký
        var rows = sets.Select((entry, index) => SetLog.Create(entry, index + 1)).ToList();
        var log = new SessionLog(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            Date = date,
            SessionName = name,
            Status = status,
            CreatedAt = at,
            UpdatedAt = at,
        };
        log._sets.AddRange(rows);
        return log;
    }
}

/// <summary>@ADR-f08-dashboard-tien-do-001: một set của nhật ký (bảng SetLogs, xoá theo nhật ký).</summary>
public sealed class SetLog : Entity<Guid>
{
    public const int ExerciseNameMaxLength = 100;

    public int Position { get; private set; }

    /// <summary>Bài trong thư viện — so sánh tiến triển theo Id này (@BR-f08-dashboard-tien-do-022).</summary>
    public Guid ExerciseId { get; private set; }

    public string ExerciseName { get; private set; } = default!;

    public decimal? Kg { get; private set; }

    public int? Reps { get; private set; }

    /// <summary>@ADR-f12-nhat-ky-checkin-002: bài của nhật ký (null = set F08 cũ).</summary>
    public Guid? ExerciseLogId { get; private set; }

    /// <summary>@ADR-f12-nhat-ky-checkin-002: số set 1…10 trong bài (null = set F08 cũ).</summary>
    public int? SetNumber { get; private set; }

    private SetLog() { }

    private SetLog(Guid id) : base(id) { }

    // Position = (Slot − 1) × 10 + SetNumber để F08 (Sets theo Position) vẫn sắp theo bài rồi số set
    internal static SetLog ForExercise(ExerciseLog exercise, int setNumber, decimal? kg, int reps) => new(Guid.CreateVersion7())
    {
        Position = (exercise.Slot - 1) * 10 + setNumber,
        ExerciseLogId = exercise.Id,
        SetNumber = setNumber,
        ExerciseId = exercise.ExerciseId,
        ExerciseName = exercise.ExerciseName,
        Kg = kg,
        Reps = reps,
    };

    internal void Update(decimal? kg, int reps)
    {
        Kg = kg;
        Reps = reps;
    }

    internal static SetLog Create(SetEntry entry, int position)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var name = entry.ExerciseName?.Trim();
        if (entry.ExerciseId == Guid.Empty || string.IsNullOrEmpty(name) || name.Length > ExerciseNameMaxLength)
            throw new DomainException("set_log.exercise_required", "Set phải thuộc một bài trong thư viện.");
        if (entry.Kg is < 0m)
            throw new DomainException("set_log.kg_invalid", "Kg không được âm.");
        if (entry.Reps is < 0)
            throw new DomainException("set_log.reps_invalid", "Reps là số nguyên không âm.");
        return new SetLog(Guid.CreateVersion7())
        {
            Position = position,
            ExerciseId = entry.ExerciseId,
            ExerciseName = name,
            Kg = entry.Kg,
            Reps = entry.Reps,
        };
    }
}
