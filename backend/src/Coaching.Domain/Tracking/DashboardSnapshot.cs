using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: một phase trong snapshot dashboard — chỉ cột Phases (+ khoảng tạm dừng của phase sống — @ADR-f10-chuyen-phase-002),
/// không nạp nội dung.
/// </summary>
public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
    IReadOnlyList<PausePeriod>? Pauses = null)
{
    /// <summary>@ADR-f10-chuyen-phase-002: lịch phase — một nguồn với Phase (khoảng đang mở chưa tính ngày nào).</summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks, Pauses ?? []);

    /// <summary>@BR-f10-chuyen-phase-032: ngày kết thúc dự kiến sau mọi lần gia hạn và tạm dừng.</summary>
    public DateOnly EndDate => Timeline.EndDate;

    /// <summary>@BR-f10-chuyen-phase-031: ngày tạm dừng của khoảng đang mở; null = không tạm dừng.</summary>
    public DateOnly? PausedSince => Pauses?.FirstOrDefault(p => p.Until is null)?.From;
}

/// <summary>@BR-f08-dashboard-tien-do-016: loại hành động gần nhất (nộp review, check-in, ghi nhật ký; chưa kích hoạt → lần gửi thông tin đăng nhập).</summary>
public enum StudentActionKind
{
    ReviewSubmitted,
    CheckIn,
    SessionLogged,
    CredentialsSent,
}

/// <summary>@BR-f09-review-tuan-057 @BR-f09-review-tuan-058: một review Đã nộp — phase + tuần, thời điểm nộp bản mới nhất.</summary>
public sealed record PendingReview(Guid PhaseId, int Week, DateTimeOffset SubmittedAt);

public sealed record StudentAction(StudentActionKind Kind, DateTimeOffset At, int? Week = null, string? Session = null);

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: dữ liệu một học viên mà <see cref="CoachTaskRules"/> cần — do DashboardSnapshotReader nạp bằng truy vấn cố định.
/// Thuộc tính init (không theo vị trí) để task sau thêm dữ liệu theo dõi mà không đổi chỗ dựng.
/// </summary>
public sealed record StudentSnapshot
{
    public required Guid Id { get; init; }

    public required string FullName { get; init; }

    public required string Email { get; init; }

    /// <summary>"họ tên email" đã chuẩn hoá không dấu (Student.SearchKey — @BR-f08-dashboard-tien-do-011).</summary>
    public required string SearchKey { get; init; }

    public required CoachingStatus CoachingStatus { get; init; }

    public required AccountStatus AccountStatus { get; init; }

    /// <summary>@BR-f08-dashboard-tien-do-017: ngày (giờ VN) lần chuyển sang Tạm dừng gần nhất; null = chưa từng.</summary>
    public DateOnly? PausedSince { get; init; }

    public IReadOnlyList<PhaseSnapshot> Phases { get; init; } = [];

    /// <summary>@BR-f08-dashboard-tien-do-016: lần gửi thông tin đăng nhập gần nhất.</summary>
    public DateTimeOffset? CredentialsSentAt { get; init; }

    /// <summary>@ADR-f08-dashboard-tien-do-003: lịch dự kiến của phase đang chạy; null = không có phase chạy.</summary>
    public PlannedSchedule? RunningSchedule { get; init; }

    /// <summary>@BR-f08-dashboard-tien-do-006: ngày có check-in (bất kỳ chỉ số nào) trong hôm kia / hôm qua.</summary>
    public IReadOnlySet<DateOnly> CheckInDays { get; init; } = new HashSet<DateOnly>();

    /// <summary>@BR-f08-dashboard-tien-do-007: ngày có nhật ký (Lưu dở / Hoàn thành / Bỏ buổi) của phase đang chạy trong hôm kia / hôm qua.</summary>
    public IReadOnlySet<DateOnly> LoggedDays { get; init; } = new HashSet<DateOnly>();

    /// <summary>@BR-f08-dashboard-tien-do-008 @BR-f09-review-tuan-057: các review đang Đã nộp, theo phase + tuần.</summary>
    public IReadOnlyList<PendingReview> SubmittedReviews { get; init; } = [];

    /// <summary>@BR-f08-dashboard-tien-do-016: hành động mới nhất do học viên làm (nộp review, check-in, ghi / cập nhật nhật ký) theo thời điểm thao tác.</summary>
    public StudentAction? LastAction { get; init; }
}
