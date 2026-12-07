using Coaching.Domain.Common;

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

    private SetLog() { }

    private SetLog(Guid id) : base(id) { }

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
