using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-001: trạng thái hiện tại của review tuần (lưu chuỗi). F09 thêm các bản nộp.</summary>
public enum WeeklyReviewStatus
{
    Submitted,
    Viewed,
    Responded,
    NeedsMoreInfo,
}

/// <summary>
/// @ADR-f09-review-tuan-001 @ADR-f08-dashboard-tien-do-001: review một tuần của phase — các bản nộp (bất biến) và hành động coach.
/// SubmittedAt = bản mới nhất, RespondedAt = hành động coach gần nhất (F08 đọc như cũ).
/// </summary>
public sealed class WeeklyReview : AggregateRoot<Guid>
{
    private readonly List<ReviewSubmission> _submissions = [];
    private readonly List<ReviewResponse> _responses = [];

    private WeeklyReview() { }

    private WeeklyReview(Guid id) : base(id) { }

    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public int WeekNumber { get; private set; }

    public WeeklyReviewStatus Status { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm nộp bản mới nhất.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-028: thời điểm hành động coach gần nhất.</summary>
    public DateTimeOffset? RespondedAt { get; private set; }

    /// <summary>@BR-f09-review-tuan-007: hạn chốt lúc nộp bản 1 (null = review F08 cũ).</summary>
    public DateTimeOffset? DeadlineAt { get; private set; }

    /// <summary>@BR-f09-review-tuan-008 @BR-f09-review-tuan-009</summary>
    public bool IsLate { get; private set; }

    public int LatestNumber { get; private set; }

    public IReadOnlyList<ReviewSubmission> Submissions => _submissions.OrderBy(s => s.Number).ToList();

    public IReadOnlyList<ReviewResponse> Responses => _responses.OrderBy(r => r.At).ToList();

    public ReviewSubmission Latest => _submissions.Single(s => s.Number == LatestNumber);

    public ReviewResponse? LatestResponse => _responses.Where(r => r.SubmissionNumber == LatestNumber).MaxBy(r => r.At);

    public ReviewSubmission Version(int number) => _submissions.FirstOrDefault(s => s.Number == number)
        ?? throw new DomainException(ReviewCodes.NotFound, "Không có bản nộp này.");

    /// <summary>@BR-f09-review-tuan-021: nộp lần đầu tạo review với bản 1; @BR-f09-review-tuan-007 @BR-f09-review-tuan-008: chốt hạn, gắn Trễ.</summary>
    public static WeeklyReview Submit(Guid studentId, Guid phaseId, int week, DateTimeOffset deadlineAt, ReviewContent content,
        string snapshotJson, DateTimeOffset at)
    {
        Owner(studentId, phaseId, week);
        ArgumentNullException.ThrowIfNull(snapshotJson);
        ArgumentNullException.ThrowIfNull(content);
        content.EnsureSubmittable();
        var review = new WeeklyReview(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            WeekNumber = week,
            Status = WeeklyReviewStatus.Submitted,
            DeadlineAt = deadlineAt,
            IsLate = ReviewDeadline.IsLate(at, deadlineAt),
            LatestNumber = 1,
            SubmittedAt = at,
        };
        review._submissions.Add(ReviewSubmission.Create(1, content, snapshotJson, at));
        return review;
    }

    /// <summary>Review F08 (seeder / test dashboard) — một bản không có nội dung, không bản chụp.</summary>
    public static WeeklyReview SubmitLegacy(Guid studentId, Guid phaseId, int weekNumber, DateTimeOffset at)
    {
        Owner(studentId, phaseId, weekNumber);
        var review = new WeeklyReview(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            WeekNumber = weekNumber,
            Status = WeeklyReviewStatus.Submitted,
            LatestNumber = 1,
            SubmittedAt = at,
        };
        review._submissions.Add(ReviewSubmission.Legacy(at));
        return review;
    }

    /// <summary>
    /// @BR-f09-review-tuan-023: nộp lại khi Đã nộp / Đã xem / Cần bổ sung → bản mới, về Đã nộp; @BR-f09-review-tuan-009: nhãn Trễ không đổi;
    /// NFR-f09-review-tuan-004: <paramref name="basedOn"/> phải là bản mới nhất.
    /// </summary>
    public void Resubmit(int basedOn, ReviewContent content, string snapshotJson, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(snapshotJson);
        EnsureDraftAllowed();
        EnsureLatest(basedOn);
        content.EnsureSubmittable();
        LatestNumber++;
        _submissions.Add(ReviewSubmission.Create(LatestNumber, content, snapshotJson, at));
        Status = WeeklyReviewStatus.Submitted;
        SubmittedAt = at;
    }

    /// <summary>@BR-f09-review-tuan-017: review Đã phản hồi không nhận nháp / bản mới.</summary>
    public void EnsureDraftAllowed()
    {
        if (Status == WeeklyReviewStatus.Responded)
            throw new DomainException(ReviewCodes.AlreadyResponded, "Review đã được phản hồi.");
    }

    /// <summary>CHỈ cho seeder/test F08 (dữ liệu dashboard): đặt trạng thái cho review cũ (Submitted đặt SubmittedAt, Responded/NeedsMoreInfo đặt RespondedAt), không tạo bản/phản hồi, không kiểm invariant F09.</summary>
    internal void LegacyTransition(WeeklyReviewStatus to, DateTimeOffset at)
    {
        Status = to;
        if (to == WeeklyReviewStatus.Submitted)
            SubmittedAt = at;
        if (to is WeeklyReviewStatus.Responded or WeeklyReviewStatus.NeedsMoreInfo)
            RespondedAt = at;
    }

    internal void ForceStatus(WeeklyReviewStatus status) => Status = status;

    private void EnsureLatest(int number)
    {
        if (number != LatestNumber)
            throw new DomainException(ReviewCodes.Stale, "Review đã có bản mới, hãy tải lại.");
    }

    private static void Owner(Guid studentId, Guid phaseId, int week)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("review.owner_required", "Review phải thuộc phase của một học viên.");
        if (week < 1)
            throw new DomainException("review.week_invalid", "Tuần của review bắt đầu từ 1.");
    }
}
