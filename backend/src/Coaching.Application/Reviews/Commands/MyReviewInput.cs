using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Commands;

/// <summary>Nội dung học viên gửi (nháp hoặc bản nộp) → <see cref="ReviewContent"/>.</summary>
internal static class MyReviewInput
{
    public static readonly Error StressInvalid = new(ReviewCodes.StressInvalid, "Mức stress từ 1 đến 10.");

    // @BR-f09-review-tuan-010: stress là số nguyên (khoảng 1–10 do ReviewContent kiểm)
    public static Result<int?> Stress(decimal? stress) => stress switch
    {
        null => (int?)null,
        { } s when s == decimal.Truncate(s) && s is >= int.MinValue and <= int.MaxValue => (int?)(int)s,
        _ => StressInvalid,
    };

    /// <summary>Video thiếu link → chuỗi rỗng → review.link_invalid (DriveLink); phần tử null → bài rỗng → review.exercise_not_in_week.</summary>
    public static ReviewContent Content(int? stress, string? note, string? photoUrl, IReadOnlyList<MyReviewVideoInput>? videos,
        IReadOnlyList<WeekExercise> weekExercises) =>
        ReviewContent.Create(stress, note, photoUrl,
            (videos ?? []).Select(v => (v?.ExerciseId ?? Guid.Empty, v?.Url ?? string.Empty)), weekExercises);
}
