namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-006: mã việc (frontend ghép câu). @BR-f08-dashboard-tien-do-010: THỨ TỰ KHAI BÁO = thứ tự ưu tiên — review chờ xem,
/// phase quá hạn, thiếu check-in, thiếu nhật ký, sắp hết phase, chưa có phase sau (chưa có phase kế tiếp / chưa có phase nào), chờ kích hoạt.
/// </summary>
public enum CoachTaskKind
{
    Review,
    Overdue,
    MissingCheckIn,
    MissingLog,
    Ending,
    NoNext,
    NoPhase,
    Pending,
}

/// <summary>Nhóm việc của dashboard (chip / mục rail có số đếm).</summary>
public enum CoachTaskGroup
{
    Review,
    Overdue,
    Missing,
    Ending,
    NoNext,
    Pending,
}

/// <summary>
/// Một việc kèm tham số: tuần review, số ngày (quá hạn / thiếu check-in), số buổi thiếu nhật ký, phase kế tiếp, review đích của "Mở review"
/// (@BR-f09-review-tuan-058).
/// </summary>
public sealed record CoachTask(CoachTaskKind Kind, IReadOnlyList<int>? Weeks = null, int? Days = null, int? Sessions = null,
    PhaseSnapshot? NextPhase = null, ReviewRef? Review = null)
{
    public CoachTaskGroup Group => Kind switch
    {
        CoachTaskKind.Review => CoachTaskGroup.Review,
        CoachTaskKind.Overdue => CoachTaskGroup.Overdue,
        CoachTaskKind.MissingCheckIn or CoachTaskKind.MissingLog => CoachTaskGroup.Missing,
        CoachTaskKind.Ending => CoachTaskGroup.Ending,
        CoachTaskKind.NoNext or CoachTaskKind.NoPhase => CoachTaskGroup.NoNext,
        CoachTaskKind.Pending => CoachTaskGroup.Pending,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null),
    };
}

/// <summary>@BR-f09-review-tuan-058: review (phase + tuần) mà việc "Review chờ xem" mở tới.</summary>
public sealed record ReviewRef(Guid PhaseId, int Week);

/// <summary>@BR-f08-dashboard-tien-do-017: loại câu "Phase và tuần".</summary>
public enum PositionKind
{
    Week,
    LastWeek,
    StartsOn,
    Overdue,
    Paused,
    None,
}

/// <summary>
/// @BR-f08-dashboard-tien-do-017 @ADR-f08-dashboard-tien-do-006: Week → tuần Week/Weeks từ From tới To; LastWeek → tuần cuối, kết thúc Date;
/// StartsOn → bắt đầu Date; Overdue → quá hạn Days ngày; Paused → tạm dừng từ Date; None → chưa có phase.
/// </summary>
public sealed record PhasePosition(PositionKind Kind, int? Week = null, int? Weeks = null, DateOnly? From = null, DateOnly? To = null,
    DateOnly? Date = null, int? Days = null);

/// <summary>Kết quả xét một học viên: phase hiện tại, vị trí, việc theo thứ tự ưu tiên, hoạt động gần nhất.</summary>
public sealed record StudentTasks(PhaseSnapshot? CurrentPhase, PhasePosition Position, IReadOnlyList<CoachTask> Tasks, StudentAction? LastActivity);
