using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public sealed record ReviewWeekData(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, ReviewWeek Week,
    IReadOnlyList<SessionLog> Logs, IReadOnlyList<CheckIn> CheckIns, int? PreviousStress, IReadOnlyList<WeekExercise> Exercises);

/// <summary>
/// @ADR-f09-review-tuan-004: nạp đủ dữ liệu tuần n−1…n một lần cho xem trước, bản chụp và gợi ý bổ sung — lần dời của phase, nhật ký + check-in của
/// tuần n−1…n. Caller chỉ nạp phase (handler học viên: <c>StudentPlanReader.LoadOwnPhaseAsync</c>), không nạp lại lần dời / nhật ký.
/// </summary>
public sealed class ReviewWeekLoader(ITrackingRepository tracking, IWeeklyReviewRepository reviews)
{
    /// <summary>null = tuần không có review (phase chưa có nội dung, số tuần ngoài phase, tuần bắt đầu sau ngày kết thúc).</summary>
    public async Task<ReviewWeekData?> LoadAsync(Guid studentId, Phase phase, int week, DateOnly today, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(phase);
        if (ReviewWeeks.Find(phase, week, today) is not { } reviewWeek)
            return null;
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var from = week > 1 ? phase.TimelineOn(reviewWeek.LastDay.AddDays(1)).WeekRange(week - 1).Start : reviewWeek.Start;
        // NFR-f09-review-tuan-006: chỉ nhật ký tuần n−1…n (kèm bài — tiến độ ghi theo ngày), không cả phase
        var logs = await tracking.ListLogsWithExercisesAsync(phase.Id, from, reviewWeek.LastDay, ct);
        var checkIns = await tracking.ListCheckInsAsync(studentId, from, reviewWeek.LastDay, ct);
        // @BR-f09-review-tuan-034: stress tuần trước = bản mới nhất của review tuần n−1
        var previous = week > 1 ? await reviews.GetAsync(studentId, phase.Id, week - 1, ct) : null;
        var schedule = StudentSchedule.Of(phase, moves, today);
        return new ReviewWeekData(phase, schedule, moves, reviewWeek, logs, checkIns, previous?.Latest.Stress,
            WeekExercises.Of(schedule, reviewWeek));
    }

    public WeekReport Report(ReviewWeekData data, int? stress)
    {
        ArgumentNullException.ThrowIfNull(data);
        return WeekReportCalculator.Calculate(data.Phase, data.Moves, data.Logs, data.CheckIns, data.Week, stress, data.PreviousStress);
    }
}
