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
public sealed record CoachTaskDto(string Kind, IReadOnlyList<int>? Weeks, int? Days, int? Sessions, NextPhaseDto? NextPhase);

/// <summary>Status: tên PhaseStatus (Draft | Scheduled).</summary>
public sealed record NextPhaseDto(string Name, string Status);

/// <summary>Kind: review | checkIn | log | credentialsSent.</summary>
public sealed record LastActivityDto(string Kind, int? Week, string? Session, DateTimeOffset At);
