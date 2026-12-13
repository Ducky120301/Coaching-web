namespace Coaching.Domain.Plans;

/// <summary>@ADR-f10-chuyen-phase-002: một khoảng tạm dừng [<see cref="From"/>, <see cref="Until"/>) theo ngày lịch; <see cref="Until"/> null = đang dừng.</summary>
public sealed record PausePeriod(DateOnly From, DateOnly? Until);

/// <summary>
/// Một tuần của phase: 7 ngày tập, từ <see cref="Start"/> tới <see cref="End"/> (ngày lịch). <see cref="PausedDays"/> = số ngày dừng nằm giữa hai mốc
/// — tuần vẫn có đủ 7 ngày tập (@BR-f10-chuyen-phase-021).
/// </summary>
public sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End, int PausedDays = 0);

/// <summary>
/// @ADR-f10-chuyen-phase-002: NGUỒN DUY NHẤT của lịch phase. Ngày kết thúc dự kiến = bắt đầu + 7×số tuần − 1 + tổng ngày dừng; ngày <c>d</c> là ngày
/// dừng nếu nằm trong một khoảng dừng; ngày tập thứ k = <c>d − bắt đầu − số ngày dừng trước d</c>; tuần n và buổi trong ngày suy từ ngày tập.
/// </summary>
public sealed class PhaseTimeline
{
    private readonly IReadOnlyList<(DateOnly From, DateOnly Until)> _pauses;

    private PhaseTimeline(DateOnly start, int weeks, IReadOnlyList<(DateOnly From, DateOnly Until)> pauses)
    {
        Start = start;
        Weeks = weeks;
        _pauses = pauses;
    }

    public static PhaseTimeline Of(DateOnly start, int weeks) => new(start, weeks, []);

    /// <summary>
    /// <paramref name="openUntil"/>: khoảng đang mở được tính tới ngày này (không gồm) — truyền hôm nay = "tính tới hôm qua" (ADR-f10-chuyen-phase-002);
    /// null = khoảng mở chưa tính ngày nào (như thể tiếp tục ngay ngày dừng).
    /// </summary>
    public static PhaseTimeline Of(DateOnly start, int weeks, IEnumerable<PausePeriod> pauses, DateOnly? openUntil = null)
    {
        ArgumentNullException.ThrowIfNull(pauses);
        var closed = pauses
            .Select(p => (p.From, Until: p.Until ?? (openUntil is { } until && until > p.From ? until : p.From)))
            .Where(p => p.Until > p.From)
            .OrderBy(p => p.From)
            .ToList();
        return new PhaseTimeline(start, weeks, closed);
    }

    public DateOnly Start { get; }

    public int Weeks { get; }

    /// <summary>@BR-f10-chuyen-phase-020: tổng số ngày đã dừng (mỗi khoảng = ngày tiếp tục − ngày tạm dừng).</summary>
    public int PausedDays => _pauses.Sum(p => p.Until.DayNumber - p.From.DayNumber);

    // @BR-f05a-phase-buoi-tap-007 @BR-f10-chuyen-phase-020: spec §1 — bắt đầu + số tuần × 7 − 1, cộng thêm tổng số ngày đã tạm dừng
    public DateOnly EndDate => Start.AddDays(7 * Weeks - 1 + PausedDays);

    /// <summary>@BR-f10-chuyen-phase-023: ngày nằm trong một khoảng dừng.</summary>
    public bool IsPausedOn(DateOnly day) => _pauses.Any(p => day >= p.From && day < p.Until);

    /// <summary>@BR-f10-chuyen-phase-021: ngày lịch của ngày tập thứ <paramref name="index"/> — mỗi khoảng dừng bắt đầu từ ngày đó trở về trước đẩy lùi.</summary>
    public DateOnly DateOfTrainingDay(int index)
    {
        var day = Start.AddDays(index);
        foreach (var (from, until) in _pauses)
        {
            if (from <= day)
                day = day.AddDays(until.DayNumber - from.DayNumber);
        }
        return day;
    }

    /// <summary>Ngày tập thứ mấy (đếm từ 0) của ngày lịch <paramref name="day"/>; trước ngày bắt đầu hoặc ngày dừng → null. Ngày quá hạn vẫn có số.</summary>
    public int? TrainingDayOf(DateOnly day)
    {
        if (day < Start || IsPausedOn(day))
            return null;
        var pausedBefore = _pauses.Where(p => p.Until <= day).Sum(p => p.Until.DayNumber - p.From.DayNumber);
        return day.DayNumber - Start.DayNumber - pausedBefore;
    }

    /// <summary>@BR-f10-chuyen-phase-021: ngày "theo lịch gốc" (= bắt đầu + ngày tập) — lịch tuần mẫu xếp buổi theo thứ của ngày này.</summary>
    public DateOnly? ScheduleDateOf(DateOnly day) => TrainingDayOf(day) is { } index ? Start.AddDays(index) : null;

    /// <summary>@BR-f05a-phase-buoi-tap-006: tuần chứa ngày <paramref name="day"/>; trước ngày bắt đầu hoặc ngày dừng → null.</summary>
    public int? WeekOf(DateOnly day) => TrainingDayOf(day) is { } index ? index / 7 + 1 : null;

    /// <summary>@BR-f10-chuyen-phase-021: tuần n gồm ngày tập 7(n−1) … 7n−1; mốc tuần còn lại lùi đúng số ngày dừng trước nó.</summary>
    public PhaseWeek WeekRange(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        var start = DateOfTrainingDay(7 * (number - 1));
        var end = DateOfTrainingDay(7 * number - 1);
        var paused = _pauses.Sum(p =>
            Math.Max(0, Math.Min(p.Until.DayNumber, end.DayNumber + 1) - Math.Max(p.From.DayNumber, start.DayNumber)));
        return new PhaseWeek(number, start, end, paused);
    }

    public IReadOnlyList<PhaseWeek> WeekRanges() => Enumerable.Range(1, Weeks).Select(WeekRange).ToList();
}
