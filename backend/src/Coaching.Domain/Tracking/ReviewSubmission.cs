using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-001 @BR-f09-review-tuan-022: một bản nộp — bất biến trừ dấu link (coach đặt).</summary>
public sealed class ReviewSubmission : Entity<Guid>
{
    private ReviewSubmission() { }

    private ReviewSubmission(Guid id) : base(id) { }

    public int Number { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public int? Stress { get; private set; }

    public string? Note { get; private set; }

    public string? PhotoUrl { get; private set; }

    public LinkMark PhotoMark { get; private set; }

    public IReadOnlyList<ReviewVideo> Videos { get; private set; } = [];

    /// <summary>@ADR-f09-review-tuan-004: JSON bản chụp WeekReport; null = bản F08 cũ.</summary>
    public string? Snapshot { get; private set; }

    internal static ReviewSubmission Create(int number, ReviewContent content, string snapshotJson, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(snapshotJson);
        return new(Guid.CreateVersion7())
        {
            Number = number,
            SubmittedAt = at,
            Stress = content.Stress,
            Note = content.Note,
            PhotoUrl = content.Photo?.Url,
            PhotoMark = LinkMark.Unchecked, // @BR-f09-review-tuan-053
            Videos = content.Videos.Select(v => v with { Mark = LinkMark.Unchecked }).ToList(),
            Snapshot = snapshotJson,
        };
    }

    internal static ReviewSubmission Legacy(DateTimeOffset at) => new(Guid.CreateVersion7()) { Number = 1, SubmittedAt = at };

    internal void MarkPhoto(LinkMark mark) => PhotoMark = mark;

    /// <summary>Thay cả list (EF nhận thay đổi cột JSON — tech-design ADR-001).</summary>
    internal void MarkVideo(Guid exerciseId, LinkMark mark) =>
        Videos = Videos.Select(v => v.ExerciseId == exerciseId ? v with { Mark = mark } : v).ToList();
}
