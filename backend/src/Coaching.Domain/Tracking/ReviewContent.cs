using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-001: dấu coach đặt cho một link của bản nộp.</summary>
public enum LinkMark
{
    Unchecked,
    Ok,
    NoAccess,
}

/// <summary>Một bài (thư viện) của các buổi dự kiến trong tuần.</summary>
public sealed record WeekExercise(Guid ExerciseId, string Name);

public static class WeekExercises
{
    /// <summary>@BR-f09-review-tuan-014: bài của các buổi học viên thấy trong lịch ở các ngày của tuần (đã tính buổi dời), theo thứ tự xuất hiện, không trùng.</summary>
    public static IReadOnlyList<WeekExercise> Of(StudentSchedule schedule, ReviewWeek week)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(week);
        return schedule.Sessions(week.Start, week.LastDay)
            .SelectMany(s => s.Content.Exercises)
            .GroupBy(e => e.ExerciseId)
            .Select(g => new WeekExercise(g.Key, g.First().Snapshot.Name))
            .ToList();
    }
}

public sealed record ReviewVideo(Guid ExerciseId, string ExerciseName, DriveLink Link, LinkMark Mark = LinkMark.Unchecked);

/// <summary>Nội dung học viên nhập (bản nộp hoặc nháp). Stress chỉ bắt buộc khi nộp (@BR-f09-review-tuan-010).</summary>
public sealed record ReviewContent
{
    public const int NoteMaxLength = 2000;
    public const int StressMin = 1;
    public const int StressMax = 10;

    private ReviewContent(int? stress, string? note, DriveLink? photo, IReadOnlyList<ReviewVideo> videos)
    {
        Stress = stress;
        Note = note;
        Photo = photo;
        Videos = videos;
    }

    public int? Stress { get; }

    public string? Note { get; }

    public DriveLink? Photo { get; }

    public IReadOnlyList<ReviewVideo> Videos { get; }

    public static ReviewContent Create(int? stress, string? note, string? photoUrl, IEnumerable<(Guid ExerciseId, string Url)> videos,
        IReadOnlyList<WeekExercise> weekExercises)
    {
        ArgumentNullException.ThrowIfNull(videos);
        ArgumentNullException.ThrowIfNull(weekExercises);
        // @BR-f09-review-tuan-010
        if (stress is { } s && s is < StressMin or > StressMax)
            throw new DomainException(ReviewCodes.StressInvalid, "Mức stress từ 1 đến 10.");
        // @BR-f09-review-tuan-011
        var text = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (text is { Length: > NoteMaxLength })
            throw new DomainException(ReviewCodes.NoteTooLong, "Ghi chú tối đa 2000 ký tự.");
        var list = new List<ReviewVideo>();
        foreach (var (exerciseId, url) in videos)
        {
            // @BR-f09-review-tuan-014
            var exercise = weekExercises.FirstOrDefault(e => e.ExerciseId == exerciseId)
                ?? throw new DomainException(ReviewCodes.ExerciseNotInWeek, "Bài không có trong các buổi của tuần.");
            // @BR-f09-review-tuan-015
            if (list.Any(v => v.ExerciseId == exerciseId))
                throw new DomainException(ReviewCodes.DuplicateExercise, "Mỗi bài chỉ có một video form.");
            list.Add(new ReviewVideo(exerciseId, exercise.Name, DriveLink.Parse(url)));
        }
        return new ReviewContent(stress, text, DriveLink.ParseOptional(photoUrl), list);
    }

    /// <summary>Dựng lại từ dữ liệu đã lưu (đã kiểm khi ghi) — dùng cho nháp đọc từ DB.</summary>
    public static ReviewContent Restore(int? stress, string? note, DriveLink? photo, IReadOnlyList<ReviewVideo> videos) =>
        new(stress, note, photo, videos);

    /// <summary>@BR-f09-review-tuan-010: nộp phải có stress.</summary>
    public void EnsureSubmittable()
    {
        if (Stress is null)
            throw new DomainException(ReviewCodes.StressRequired, "Chọn mức stress tuần này.");
    }
}
