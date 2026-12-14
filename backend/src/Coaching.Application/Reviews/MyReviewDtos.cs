namespace Coaching.Application.Reviews;

/// <summary>@ADR-f09-review-tuan-008 NFR-f09-review-tuan-002: DTO học viên — KHÔNG có ghi chú nội bộ, dấu link, mục tiêu phase sau.</summary>
public sealed record MyReviewListDto(IReadOnlyList<MyReviewWeekDto> Weeks, IReadOnlyList<MyFeedbackDto> Feedback);

public sealed record MyReviewWeekDto(Guid PhaseId, string PhaseName, int Week, DateOnly From, DateOnly To, DateTimeOffset Deadline, string Status,
    bool Late, DateTimeOffset? SubmittedAt, DateTimeOffset? RespondedAt);

public sealed record MyExerciseCommentDto(string Name, string Comment);

public sealed record MyFeedbackDto(Guid PhaseId, string PhaseName, int Week, DateTimeOffset RespondedAt, string? WeekComment,
    IReadOnlyList<MyExerciseCommentDto> Exercises);

public sealed record MyReviewVideoDto(Guid ExerciseId, string Name, string Url);

public sealed record MyReviewFormDto(int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoDto> Videos);

public sealed record MyWeekExerciseDto(Guid ExerciseId, string Name);

public sealed record MyMoreInfoDto(IReadOnlyList<string> Items, DateTimeOffset At);

public sealed record MyReviewFeedbackDto(string? WeekComment, IReadOnlyList<MyExerciseCommentDto> Exercises, DateTimeOffset At);

public sealed record MyReviewDto(Guid PhaseId, string PhaseName, int Week, int WeekCount, DateOnly From, DateOnly To, DateTimeOffset Deadline,
    string Status, bool Late, int LatestNumber, bool CanEdit, string? BlockedCode, WeekReportDto? Report, MyReviewFormDto Form, bool HasDraft,
    IReadOnlyList<MyWeekExerciseDto> Exercises, MyMoreInfoDto? MoreInfo, MyReviewFeedbackDto? Feedback);
