using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-003 @ADR-f09-review-tuan-010: hạn review = ngày cuối tuần + OffsetDays, lúc Time (giây 59), giờ Việt Nam.</summary>
public sealed record ReviewDeadline
{
    public const int MaxOffsetDays = 6;
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    private ReviewDeadline(int offsetDays, TimeOnly time)
    {
        OffsetDays = offsetDays;
        Time = new TimeOnly(time.Hour, time.Minute);
    }

    public int OffsetDays { get; }

    public TimeOnly Time { get; }

    /// <summary>@BR-f09-review-tuan-005: 23:59:59 ngày cuối tuần.</summary>
    public static readonly ReviewDeadline Default = new(0, new TimeOnly(23, 59));

    /// <summary>@BR-f09-review-tuan-055: 0–6 ngày sau ngày cuối tuần + giờ phút.</summary>
    public static ReviewDeadline Create(int offsetDays, TimeOnly time)
    {
        if (offsetDays is < 0 or > MaxOffsetDays)
            throw new DomainException(ReviewCodes.DeadlineInvalid, "Hạn review là 0 đến 6 ngày sau ngày cuối tuần.");
        return new ReviewDeadline(offsetDays, time);
    }

    /// <summary>@BR-f09-review-tuan-006</summary>
    public DateTimeOffset DeadlineFor(DateOnly lastDay) =>
        new(lastDay.AddDays(OffsetDays).ToDateTime(new TimeOnly(Time.Hour, Time.Minute, 59)), Vietnam);

    /// <summary>@ADR-f09-review-tuan-003: cắt thời điểm nộp (giờ VN) về giây rồi so — 23:59:59.999 vẫn đúng hạn.</summary>
    public static bool IsLate(DateTimeOffset at, DateTimeOffset deadline)
    {
        var vn = at.ToOffset(Vietnam);
        var second = new DateTimeOffset(vn.Year, vn.Month, vn.Day, vn.Hour, vn.Minute, vn.Second, Vietnam);
        return second > deadline;
    }
}
