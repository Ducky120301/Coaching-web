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
    public void EnsureDraftAllowed() => EnsureNotResponded();

    private void EnsureNotResponded()
    {
        if (Status == WeeklyReviewStatus.Responded)
            throw new DomainException(ReviewCodes.AlreadyResponded, "Review đã được phản hồi.");
    }

    /// <summary>
    /// CHỈ cho seeder/test F08 (dữ liệu dashboard): đặt trạng thái cho review cũ (Submitted đặt SubmittedAt, Responded/NeedsMoreInfo đặt RespondedAt
    /// và thêm một hành động coach rỗng trên bản mới nhất — như Liquibase v0.14.0-0001 chuyển review cũ, để hoạt động gần đây đọc từ bản/hành động
    /// vẫn thấy nó — @BR-f09-review-tuan-059), không tạo bản, không kiểm invariant F09.
    /// </summary>
    internal void LegacyTransition(WeeklyReviewStatus to, DateTimeOffset at)
    {
        Status = to;
        if (to == WeeklyReviewStatus.Submitted)
            SubmittedAt = at;
        if (to is WeeklyReviewStatus.Responded or WeeklyReviewStatus.NeedsMoreInfo)
        {
            RespondedAt = at;
            _responses.Add(new ReviewResponse(Guid.CreateVersion7())
            {
                Kind = to == WeeklyReviewStatus.Responded ? ReviewResponseKind.Responded : ReviewResponseKind.MoreInfo,
                SubmissionNumber = LatestNumber,
                At = at,
            });
        }
    }

    /// <summary>@BR-f09-review-tuan-039 @ADR-f09-review-tuan-006: coach mở bản mới nhất của review Đã nộp → Đã xem; trường hợp khác không đổi.</summary>
    public void MarkViewed(int number)
    {
        if (number == LatestNumber && Status == WeeklyReviewStatus.Submitted)
            Status = WeeklyReviewStatus.Viewed;
    }

    /// <summary>@BR-f09-review-tuan-043: phản hồi khi Đã nộp / Đã xem / Cần bổ sung → Đã phản hồi.</summary>
    public void Respond(int number, ReviewFeedback feedback, IReadOnlyList<WeekExercise> weekExercises, Guid byUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(feedback);
        ArgumentNullException.ThrowIfNull(weekExercises);
        ArgumentNullException.ThrowIfNull(feedback.Exercises);
        EnsureNotResponded(); // Đã phản hồi → review.already_responded
        EnsureLatest(number);
        var week = Clean(feedback.WeekComment);
        var comments = new List<ExerciseComment>();
        foreach (var (exerciseId, comment) in feedback.Exercises)
        {
            var text = Clean(comment);
            if (text is null)
                continue;
            // @BR-f09-review-tuan-042
            var exercise = weekExercises.FirstOrDefault(e => e.ExerciseId == exerciseId)
                ?? throw new DomainException(ReviewCodes.ExerciseNotInWeek, "Bài không có trong các buổi của tuần.");
            // @BR-f09-review-tuan-060
            if (comments.Any(c => c.ExerciseId == exerciseId))
                throw new DomainException(ReviewCodes.DuplicateExercise, "Mỗi bài chỉ có một nhận xét.");
            comments.Add(new ExerciseComment(exerciseId, exercise.Name, text));
        }
        // @BR-f09-review-tuan-040: ít nhất một nhận xét, ghi chú nội bộ không tính
        if (week is null && comments.Count == 0)
            throw new DomainException(ReviewCodes.FeedbackEmpty, "Cần ít nhất một nhận xét.");
        var note = Clean(feedback.InternalNote);
        // @BR-f09-review-tuan-041
        if ((week?.Length ?? 0) > ReviewFeedback.CommentMaxLength || comments.Any(c => c.Comment.Length > ReviewFeedback.CommentMaxLength)
            || (note?.Length ?? 0) > ReviewFeedback.CommentMaxLength)
            throw new DomainException(ReviewCodes.CommentTooLong, "Nhận xét và ghi chú nội bộ tối đa 2000 ký tự.");
        _responses.Add(new ReviewResponse(Guid.CreateVersion7())
        {
            Kind = ReviewResponseKind.Responded,
            SubmissionNumber = number,
            At = at,
            ByUserId = byUserId,
            WeekComment = week,
            ExerciseComments = comments,
            InternalNote = note,
        });
        Status = WeeklyReviewStatus.Responded;
        RespondedAt = at;
    }

    /// <summary>@BR-f09-review-tuan-047: yêu cầu bổ sung khi Đã nộp / Đã xem → Cần bổ sung.</summary>
    public void RequestMoreInfo(int number, IReadOnlyList<string> items, Guid byUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (Status is not (WeeklyReviewStatus.Submitted or WeeklyReviewStatus.Viewed))
            throw new DomainException(ReviewCodes.NotPending, "Review không còn chờ xử lý.");
        EnsureLatest(number);
        // @BR-f09-review-tuan-044
        if (items.Count == 0)
            throw new DomainException(ReviewCodes.ItemsEmpty, "Chọn ít nhất một mục cần bổ sung.");
        // @BR-f09-review-tuan-045
        if (items.Count > ReviewResponse.MaxItems)
            throw new DomainException(ReviewCodes.ItemsTooMany, "Tối đa 10 mục cần bổ sung.");
        var cleaned = new List<string>();
        foreach (var item in items)
        {
            // @BR-f09-review-tuan-046
            var text = Clean(item);
            if (text is null || text.Length > ReviewResponse.ItemMaxLength)
                throw new DomainException(ReviewCodes.ItemInvalid, "Mỗi mục cần bổ sung không trống, tối đa 200 ký tự.");
            cleaned.Add(text);
        }
        _responses.Add(new ReviewResponse(Guid.CreateVersion7())
        {
            Kind = ReviewResponseKind.MoreInfo,
            SubmissionNumber = number,
            At = at,
            ByUserId = byUserId,
            Items = cleaned,
        });
        Status = WeeklyReviewStatus.NeedsMoreInfo;
        RespondedAt = at;
    }

    /// <summary>@BR-f09-review-tuan-052: đánh dấu link của bản mới nhất (mọi trạng thái); <paramref name="exerciseId"/> null = ảnh bốn góc.</summary>
    public void MarkLink(int number, Guid? exerciseId, LinkMark mark)
    {
        // @BR-f09-review-tuan-052: dấu link chỉ là Mở được / Chưa cấp quyền
        if (mark is not (LinkMark.Ok or LinkMark.NoAccess))
            throw new DomainException(ReviewCodes.MarkInvalid, "Dấu link chỉ là Mở được hoặc Chưa cấp quyền.");
        EnsureLatest(number);
        var latest = Latest;
        if (exerciseId is { } id)
        {
            if (latest.Videos.All(v => v.ExerciseId != id))
                throw new DomainException(ReviewCodes.NotFound, "Bản nộp không có video form của bài này.");
            latest.MarkVideo(id, mark);
        }
        else
        {
            if (latest.PhotoUrl is null)
                throw new DomainException(ReviewCodes.NotFound, "Bản nộp không có link ảnh bốn góc.");
            latest.MarkPhoto(mark);
        }
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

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
