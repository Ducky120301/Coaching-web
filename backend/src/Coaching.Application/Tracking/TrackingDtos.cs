using Coaching.Application.Plans;

namespace Coaching.Application.Tracking;

// ── Dashboard (GET /api/admin/dashboard) — @ADR-f08-dashboard-tien-do-006: mã + tham số, frontend ghép câu ──────────────────────

/// <summary>Today = ngày giờ VN của lần xem; Groups đếm sau tìm/lọc (Task 4); Rows theo nhóm đang chọn.</summary>
public sealed record DashboardDto(DateOnly Today, IReadOnlyList<DashboardGroupDto> Groups, IReadOnlyList<DashboardRowDto> Rows);

/// <summary>Key: all | review | overdue | missing | ending | noNext | pending.</summary>
public sealed record DashboardGroupDto(string Key, int Count);

/// <summary>Status: active | pending | paused | ended (badge + bộ lọc trạng thái). CoachingStatus / AccountStatus: tên enum.</summary>
public sealed record DashboardRowDto(
    Guid StudentId,
    string FullName,
    string Email,
    string Status,
    string CoachingStatus,
    string AccountStatus,
    DashboardPhaseDto? Phase,
    PhasePositionDto Position,
    IReadOnlyList<CoachTaskDto> Tasks,
    LastActivityDto? LastActivity);

/// <summary>Phase hiện tại; Week = tuần đang chạy (null khi chưa chạy hoặc quá hạn). Status: tên PhaseStatus.</summary>
public sealed record DashboardPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, int? Week, int Weeks);

/// <summary>Kind: week | lastWeek | startsOn | overdue | paused | none.</summary>
public sealed record PhasePositionDto(string Kind, int? Week, int? Weeks, DateOnly? From, DateOnly? To, DateOnly? Date, int? Days);

/// <summary>Kind: review | overdue | missingCheckIn | missingLog | ending | noNext | noPhase | pending.</summary>
/// <remarks>@BR-f09-review-tuan-058: Review = review đích của "Mở review" (kind review).</remarks>
public sealed record CoachTaskDto(string Kind, IReadOnlyList<int>? Weeks, int? Days, int? Sessions, NextPhaseDto? NextPhase, ReviewRefDto? Review);

/// <summary>@BR-f09-review-tuan-058: phase + tuần của review đích.</summary>
public sealed record ReviewRefDto(Guid PhaseId, int Week);

/// <summary>Status: tên PhaseStatus (Draft | Scheduled).</summary>
public sealed record NextPhaseDto(string Name, string Status);

/// <summary>Kind: review | checkIn | log | credentialsSent.</summary>
public sealed record LastActivityDto(string Kind, int? Week, string? Session, DateTimeOffset At);

// ── Tiến độ phase (GET /api/admin/students/{id}/phases/{phaseId}/progress) — @ADR-f08-dashboard-tien-do-005 ─────────────────────

/// <summary>Previous / Comparison: phase liền trước và thay đổi (Task 6; Task 5 trả null / rỗng).</summary>
public sealed record PhaseProgressDto(
    ProgressPhaseDto Phase,
    IReadOnlyList<ProgressWeekDto> Weeks,
    PhaseSummaryDto Summary,
    PhaseSummaryDto? Previous,
    IReadOnlyList<ComparisonRowDto> Comparison);

public sealed record ProgressPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, DateOnly? EndedOn, int Weeks);

public sealed record SessionCountDto(int Planned, int Completed);

/// <summary>
/// Code: weight | steps | sleep | trainingAdherence | dietAdherence | waist. Target: chỉ tiêu bước / ngủ; TargetText: chỉ tiêu cân nặng nguyên văn;
/// cả hai null = "—". Average null = không có ngày nào có giá trị. Không có trường đánh giá đạt / không đạt (@BR-f08-dashboard-tien-do-024).
/// </summary>
public sealed record ProgressMetricDto(string Code, TargetDto? Target, string? TargetText, decimal? Average, int Days);

public sealed record ExerciseVolumeDto(Guid ExerciseId, string Name, decimal Kg);

public sealed record ProgressWeekDto(
    int Number,
    DateOnly From,
    DateOnly To,
    bool Partial,
    int DaysPassed,
    SessionCountDto Sessions,
    IReadOnlyList<ProgressMetricDto> Metrics,
    IReadOnlyList<ExerciseVolumeDto> Volume,
    // BUG-07 @BR-f08-dashboard-tien-do-023: chỉ tiêu buổi tập của tuần = số buổi dự kiến của cả tuần
    int SessionsTarget);

/// <summary>Weeks = số tuần của phase; StartedWeeks = số tuần đã bắt đầu; Averages trên mọi ngày có giá trị; VolumePerWeek = tổng / số tuần đã bắt đầu.</summary>
public sealed record PhaseSummaryDto(
    Guid Id,
    string Name,
    int Weeks,
    int StartedWeeks,
    int DaysPassed,
    SessionCountDto Sessions,
    IReadOnlyList<ProgressMetricDto> Averages,
    IReadOnlyList<ExerciseVolumeDto> VolumePerWeek);

/// <summary>
/// Một dòng thay đổi giữa phase liền trước và phase đang xem: Code = mã chỉ số hoặc "volume" (kèm ExerciseId, Name); Change = chênh lệch tuyệt đối
/// (Unit kg | steps | hours | cm | null) hoặc % (Unit "%"); null = không có thay đổi. Không có nhãn đánh giá (@BR-f08-dashboard-tien-do-027).
/// </summary>
public sealed record ComparisonRowDto(string Code, Guid? ExerciseId, string? Name, decimal? Previous, decimal? Current, decimal? Change, string? Unit);

// ── Hoạt động gần đây (GET /api/admin/students/{id}/activities) — @BR-f08-dashboard-tien-do-028 ───────────────────────────────

/// <summary>
/// Kind: reviewSubmitted | reviewResponded | reviewMoreInfo | checkIn | sessionLogged | phase | account; Actor: student | coach | system.
/// At theo giờ Việt Nam. Tham số theo Kind: Week (review), Date (check-in, nhật ký), Session + SessionStatus (nhật ký), PhaseName + Action + Label + To
/// (lịch sử phase), AccountEvent (tên AccountEventType). Frontend ghép câu (@ADR-f08-dashboard-tien-do-006).
/// </summary>
public sealed record ActivityDto(
    DateTimeOffset At,
    string Kind,
    string Actor,
    int? Week,
    DateOnly? Date,
    string? Session,
    string? SessionStatus,
    string? PhaseName,
    string? Action,
    string? Label,
    string? To,
    string? AccountEvent);
