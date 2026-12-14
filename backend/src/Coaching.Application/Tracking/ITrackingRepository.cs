using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: đọc dữ liệu theo dõi của MỘT học viên (tiến độ, hoạt động). Không kiểm quyền — handler kiểm học viên / phase
/// thuộc coach trước khi gọi (NFR-f08-dashboard-tien-do-002). Chỉ đọc (không theo dõi thay đổi).
/// </summary>
public interface ITrackingRepository
{
    /// <summary>Nhật ký (kèm set) của các phase, theo ngày.</summary>
    Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f09-review-tuan-004 NFR-f09-review-tuan-006: nhật ký (kèm bài và set) của một phase có ngày trong [<paramref name="from"/>, <paramref name="to"/>],
    /// theo ngày — chỉ cho review (tuần n−1…n); caller khác dùng <see cref="ListLogsAsync"/> (chỉ set).
    /// </summary>
    Task<IReadOnlyList<SessionLog>> ListLogsWithExercisesAsync(Guid phaseId, DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>Check-in của học viên có ngày trong [<paramref name="from"/>, <paramref name="to"/>], theo ngày.</summary>
    Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);

    /// <summary>
    /// @BR-f09-review-tuan-059 @ADR-f09-review-tuan-011: mọi bản nộp và mọi hành động coach (phản hồi / yêu cầu bổ sung) trên review của học viên —
    /// không theo thứ tự (handler sắp).
    /// </summary>
    Task<IReadOnlyList<ReviewEvent>> ListReviewEventsAsync(Guid studentId, CancellationToken ct = default);
}

/// <summary>
/// @BR-f09-review-tuan-059: một hoạt động trên review — <see cref="Kind"/> = "reviewSubmitted" | "reviewResponded" | "reviewMoreInfo";
/// <see cref="Number"/> = số bản (bản nộp) hoặc bản được xử lý (hành động coach).
/// </summary>
public sealed record ReviewEvent(Guid ReviewId, int Week, string Kind, int Number, DateTimeOffset At);
