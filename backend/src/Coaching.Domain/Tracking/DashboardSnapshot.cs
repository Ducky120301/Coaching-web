using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-004: một phase trong snapshot dashboard — chỉ cột Phases, không nạp nội dung.</summary>
public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn)
{
    /// <summary>Ngày kết thúc dự kiến = bắt đầu + số tuần × 7 − 1 (spec §1).</summary>
    public DateOnly EndDate => PhaseCalendar.EndDate(StartDate, Weeks);
}

/// <summary>@BR-f08-dashboard-tien-do-016: loại hành động gần nhất (nộp review, check-in, ghi nhật ký; chưa kích hoạt → lần gửi thông tin đăng nhập).</summary>
public enum StudentActionKind
{
    ReviewSubmitted,
    CheckIn,
    SessionLogged,
    CredentialsSent,
}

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
}
