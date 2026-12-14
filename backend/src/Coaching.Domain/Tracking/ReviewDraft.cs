using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-002 @BR-f09-review-tuan-016: nháp review của một tuần — aggregate riêng, không phải bản nộp.</summary>
public sealed class ReviewDraft : AggregateRoot<Guid>
{
    private ReviewDraft() { }

    private ReviewDraft(Guid id) : base(id) { }

    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public int WeekNumber { get; private set; }

    public int? Stress { get; private set; }

    public string? Note { get; private set; }

    public string? PhotoUrl { get; private set; }

    public IReadOnlyList<ReviewVideo> Videos { get; private set; } = [];

    public DateTimeOffset UpdatedAt { get; private set; }

    public ReviewContent Content => ReviewContent.Restore(Stress, Note, DriveLink.ParseOptional(PhotoUrl), Videos);

    public static ReviewDraft Create(Guid studentId, Guid phaseId, int week, ReviewContent content, DateTimeOffset at)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("review.owner_required", "Review phải thuộc phase của một học viên.");
        if (week < 1)
            throw new DomainException("review.week_invalid", "Tuần của review bắt đầu từ 1.");
        var draft = new ReviewDraft(Guid.CreateVersion7()) { StudentId = studentId, PhaseId = phaseId, WeekNumber = week };
        draft.Save(content, at);
        return draft;
    }

    public void Save(ReviewContent content, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        Stress = content.Stress;
        Note = content.Note;
        PhotoUrl = content.Photo?.Url;
        Videos = content.Videos.ToList();
        UpdatedAt = at;
    }
}
