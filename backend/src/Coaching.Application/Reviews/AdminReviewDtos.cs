namespace Coaching.Application.Reviews;

/// <summary>Một tuần trong danh sách review của học viên phía coach (AD06). Status = trạng thái review hoặc "NotSubmitted".</summary>
public sealed record AdminReviewWeekDto(Guid PhaseId, string PhaseName, int Week, int WeekCount, DateOnly From, DateOnly To, string Status, bool Late,
    int LatestNumber, DateTimeOffset? SubmittedAt);

public sealed record AdminStudentRefDto(Guid Id, string FullName);

public sealed record AdminVersionDto(int Number, DateTimeOffset SubmittedAt);

/// <summary>Key = "photo" (ảnh bốn góc) hoặc ExerciseId của video form; Mark = Unchecked / Ok / NoAccess.</summary>
public sealed record AdminReviewLinkDto(string Key, string Label, string Url, string Mark);

public sealed record AdminExerciseDto(Guid ExerciseId, string Name);

public sealed record AdminExerciseCommentDto(Guid ExerciseId, string Name, string Comment);

public sealed record AdminReviewResponseDto(string? WeekComment, IReadOnlyList<AdminExerciseCommentDto> Exercises, string? InternalNote,
    DateTimeOffset At, Guid By);

public sealed record AdminMoreInfoDto(IReadOnlyList<string> Items, DateTimeOffset At, Guid By);

/// <summary>@ADR-f09-review-tuan-008: DTO coach — có ghi chú nội bộ, dấu link, gợi ý. PhaseNumber = số thứ tự phase theo ngày bắt đầu, không tính Nháp
/// (0 nếu phase là Nháp — không xảy ra vì review chỉ có ở phase đã chạy).
/// PlanUpdateFrom (BUG-04) = ngày đầu tuần n+1 khi phase nhận được phiên bản hiệu lực từ ngày đó; null = ẩn "Cập nhật giáo án từ tuần n+1".</summary>
public sealed record AdminReviewDto(AdminStudentRefDto Student, Guid PhaseId, int PhaseNumber, string PhaseName, int Week, int WeekCount, DateOnly From, DateOnly To,
    DateTimeOffset Deadline, bool Late, string Status, int LatestNumber, int Number, DateTimeOffset SubmittedAt, IReadOnlyList<AdminVersionDto> Versions,
    int? Stress, string? Note, IReadOnlyList<AdminReviewLinkDto> Links, WeekReportDto? Report, IReadOnlyList<AdminExerciseDto> Exercises,
    AdminReviewResponseDto? Response, AdminMoreInfoDto? MoreInfo, IReadOnlyList<string> Suggestions, DateOnly? PlanUpdateFrom);
