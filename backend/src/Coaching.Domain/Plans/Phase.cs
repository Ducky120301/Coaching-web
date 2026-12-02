using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-001: phase của chương trình — đơn vị soạn/lưu/khoá lạc quan; sở hữu buổi tập (PhaseSession).
/// CoachId/StudentId chép từ chương trình để lọc theo coach (NFR-f05a-phase-buoi-tap-002).
/// </summary>
public sealed class Phase : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int GoalMaxLength = 200;
    public const int NoteMaxLength = 2000;
    public const int MinWeeks = 1;
    public const int MaxWeeks = 52;
    public const int MinSessions = 1;
    public const int MaxSessions = 7;

    private readonly List<PhaseSession> _sessions = [];

    public Guid ProgramId { get; private set; }

    public Guid CoachId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Name { get; private set; } = default!;

    public DateOnly StartDate { get; private set; }

    public int Weeks { get; private set; }

    public int SessionsPerWeek { get; private set; }

    public string? Goal { get; private set; }

    public string? ScheduleNote { get; private set; }

    public PhaseStatus Status { get; private set; }

    /// <summary>rowversion do SQL Server sinh, dùng chặn ghi đè khi lưu nháp.</summary>
    public byte[] Version { get; private set; } = [];

    // @BR-f05a-phase-buoi-tap-007
    public DateOnly EndDate => PhaseCalendar.EndDate(StartDate, Weeks);

    public IReadOnlyList<PhaseSession> Sessions => _sessions.OrderBy(s => s.Position).ToList();

    private Phase() { }

    private Phase(Guid id) : base(id) { }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002: phase thuộc chương trình của học viên, mới tạo luôn là Nháp
    public static Phase CreateDraft(Guid programId, Guid coachId, Guid studentId, PhaseInfo info)
    {
        if (programId == Guid.Empty || coachId == Guid.Empty || studentId == Guid.Empty)
            throw new DomainException("phase.owner_required", "Phase phải thuộc chương trình của một học viên.");

        var phase = new Phase(Guid.CreateVersion7())
        {
            ProgramId = programId,
            CoachId = coachId,
            StudentId = studentId,
            Status = PhaseStatus.Draft,
        };
        phase.UpdateInfo(info);
        return phase;
    }

    /// <summary>@ADR-f05a-phase-buoi-tap-001: kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.</summary>
    public void UpdateInfo(PhaseInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        // @BR-f05a-phase-buoi-tap-003
        var name = info.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("phase.name_required", "Nhập tên phase.");
        if (name.Length > NameMaxLength)
            throw new DomainException("phase.name_too_long", $"Tên phase tối đa {NameMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-004: bắt buộc, ngày quá khứ vẫn được
        if (info.StartDate is not { } start)
            throw new DomainException("phase.start_required", "Chọn ngày bắt đầu phase.");

        // @BR-f05a-phase-buoi-tap-005
        if (info.Weeks is not { } weeks || weeks is < MinWeeks or > MaxWeeks)
            throw new DomainException("phase.weeks_out_of_range", $"Số tuần phải từ {MinWeeks} đến {MaxWeeks}.");

        if (info.SessionsPerWeek is not { } sessionsPerWeek || sessionsPerWeek is < MinSessions or > MaxSessions)
            throw new DomainException("phase.sessions_per_week_out_of_range",
                $"Số buổi mỗi tuần phải từ {MinSessions} đến {MaxSessions}.");

        // @BR-f05a-phase-buoi-tap-010
        var goal = OptionalText.Normalize(info.Goal, GoalMaxLength, "phase.goal_too_long",
            $"Mục tiêu phase tối đa {GoalMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-011
        var note = OptionalText.Normalize(info.ScheduleNote, NoteMaxLength, "phase.note_too_long",
            $"Ghi chú lịch tuần tối đa {NoteMaxLength} ký tự.");

        Name = name;
        StartDate = start;
        Weeks = weeks;
        SessionsPerWeek = sessionsPerWeek;
        Goal = goal;
        ScheduleNote = note;
    }

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-008: khoảng ngày của phase này (StartDate…EndDate) chung ít nhất một ngày với khoảng kia.
    /// Phase nào cần so (Đã lên lịch / Đang chạy cùng chương trình — BR-f05a-phase-buoi-tap-009) do handler chọn.
    /// </summary>
    public bool OverlapsWith(DateOnly otherStart, DateOnly otherEnd) => StartDate <= otherEnd && otherStart <= EndDate;
}
