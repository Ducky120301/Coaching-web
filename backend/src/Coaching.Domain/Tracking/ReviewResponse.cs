using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

public enum ReviewResponseKind
{
    Responded,
    MoreInfo,
}

public sealed record ExerciseComment(Guid ExerciseId, string ExerciseName, string Comment);

/// <summary>@ADR-f09-review-tuan-001: một hành động của coach trên một bản — phản hồi hoặc yêu cầu bổ sung.</summary>
public sealed class ReviewResponse : Entity<Guid>
{
    private ReviewResponse() { }

    internal ReviewResponse(Guid id) : base(id) { }

    public ReviewResponseKind Kind { get; internal set; }

    public int SubmissionNumber { get; internal set; }

    public DateTimeOffset At { get; internal set; }

    public Guid ByUserId { get; internal set; }

    public string? WeekComment { get; internal set; }

    public IReadOnlyList<ExerciseComment> ExerciseComments { get; internal set; } = [];

    /// <summary>BR-14 / NFR-f09-review-tuan-002: chỉ coach thấy.</summary>
    public string? InternalNote { get; internal set; }

    public IReadOnlyList<string> Items { get; internal set; } = [];
}
