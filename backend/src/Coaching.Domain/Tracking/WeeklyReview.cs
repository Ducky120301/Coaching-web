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
/// @ADR-f08-dashboard-tien-do-001: review một tuần của phase — F08 đọc trạng thái hiện tại, thời điểm nộp (gần nhất) và thời điểm coach phản hồi.
/// Chuyển trạng thái có kiểm tra (CLAUDE.md: Draft → Submitted → Viewed → Responded, cộng NeedsMoreInfo); nộp lại đưa về Submitted.
/// </summary>
public sealed class WeeklyReview : AggregateRoot<Guid>
{
    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public int WeekNumber { get; private set; }

    public WeeklyReviewStatus Status { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm học viên nộp (hoặc nộp lại) gần nhất.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-028: thời điểm coach phản hồi (hành động của coach).</summary>
    public DateTimeOffset? RespondedAt { get; private set; }

    private WeeklyReview() { }

    private WeeklyReview(Guid id) : base(id) { }

    public static WeeklyReview Submit(Guid studentId, Guid phaseId, int weekNumber, DateTimeOffset at)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("review.owner_required", "Review phải thuộc phase của một học viên.");
        if (weekNumber < 1)
            throw new DomainException("review.week_invalid", "Tuần của review bắt đầu từ 1.");
        return new WeeklyReview(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            WeekNumber = weekNumber,
            Status = WeeklyReviewStatus.Submitted,
            SubmittedAt = at,
        };
    }

    public void MarkViewed()
    {
        if (Status == WeeklyReviewStatus.Viewed)
            return;
        Ensure(WeeklyReviewStatus.Submitted);
        Status = WeeklyReviewStatus.Viewed;
    }

    public void Respond(DateTimeOffset at)
    {
        Ensure(WeeklyReviewStatus.Submitted, WeeklyReviewStatus.Viewed);
        Status = WeeklyReviewStatus.Responded;
        RespondedAt = at;
    }

    public void RequestMoreInfo(DateTimeOffset at)
    {
        Ensure(WeeklyReviewStatus.Submitted, WeeklyReviewStatus.Viewed);
        Status = WeeklyReviewStatus.NeedsMoreInfo;
        RespondedAt = at;
    }

    public void Resubmit(DateTimeOffset at)
    {
        Ensure(WeeklyReviewStatus.NeedsMoreInfo);
        Status = WeeklyReviewStatus.Submitted;
        SubmittedAt = at;
    }

    private void Ensure(params WeeklyReviewStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new DomainException("review.transition_invalid", "Review không chuyển được sang trạng thái này.");
    }
}
