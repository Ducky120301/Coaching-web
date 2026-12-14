using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Một tuần có review: <see cref="LastDay"/> đã lùi theo ngày dừng và cắt ở ngày phase kết thúc; <see cref="PausedDays"/> là ngày dừng trong [Start, LastDay].</summary>
public sealed record ReviewWeek(int Number, DateOnly Start, DateOnly LastDay, int PausedDays)
{
    /// <summary>Số ngày tập của tuần — mẫu số "x/7 ngày" (= 7 khi tuần trọn).</summary>
    public int TrainingDays => LastDay.DayNumber - Start.DayNumber + 1 - PausedDays;
}

/// <summary>@ADR-f09-review-tuan-003: các tuần có review của một phase — nguồn lịch duy nhất là PhaseTimeline (F10).</summary>
public static class ReviewWeeks
{
    public static IReadOnlyList<ReviewWeek> Of(Phase phase, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        // @BR-f09-review-tuan-001: chỉ phase Đang chạy / Tạm dừng / Đã kết thúc
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            return [];
        // @ADR-f09-review-tuan-003: khoảng dừng đang mở tính cả hôm nay là ngày dừng (khớp StudentSchedule.IsPausedOn)
        var timeline = phase.TimelineOn(today.AddDays(1));
        var weeks = new List<ReviewWeek>();
        for (var number = 1; number <= phase.Weeks; number++) // @BR-f09-review-tuan-001: không có tuần sau tuần cuối
        {
            var range = timeline.WeekRange(number);
            // @BR-f09-review-tuan-003: tuần bắt đầu sau ngày kết thúc không có review
            if (phase.EndedOn is { } ended && range.Start > ended)
                break;
            // @BR-f09-review-tuan-002: tuần chứa ngày kết thúc dừng ở ngày đó
            var last = phase.EndedOn is { } end && end < range.End ? end : range.End;
            var paused = 0;
            for (var day = range.Start; day <= last; day = day.AddDays(1))
                paused += timeline.IsPausedOn(day) ? 1 : 0;
            weeks.Add(new ReviewWeek(number, range.Start, last, paused));
        }
        return weeks;
    }

    public static ReviewWeek? Find(Phase phase, int number, DateOnly today) =>
        Of(phase, today).FirstOrDefault(w => w.Number == number);

    /// <summary>@BR-f09-review-tuan-004: tuần đã tới ngày cuối, mới nhất trước.</summary>
    public static IReadOnlyList<ReviewWeek> Ended(Phase phase, DateOnly today) =>
        Of(phase, today).Where(w => w.LastDay <= today).OrderByDescending(w => w.Number).ToList();
}
