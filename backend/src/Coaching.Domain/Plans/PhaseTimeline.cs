namespace Coaching.Domain.Plans;

/// <summary>Một tuần của phase: 7 ngày tập, từ <see cref="Start"/> tới <see cref="End"/> (ngày lịch).</summary>
public sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End);

/// <summary>
/// @ADR-f10-chuyen-phase-002: NGUỒN DUY NHẤT của lịch phase — ngày kết thúc dự kiến, tuần n, ngày tập của một ngày lịch. Mọi chỗ cần các giá trị
/// này (Phase, PhaseOverlap, PlannedSchedule, PhaseSnapshot, DTO, CoachTaskRules, PhaseProgressCalculator) đi qua lớp này. Task 1 (prefactor) chưa
/// có khoảng tạm dừng: ngày tập thứ k (đếm từ 0) là ngày bắt đầu + k.
/// </summary>
public sealed class PhaseTimeline
{
    private PhaseTimeline(DateOnly start, int weeks)
    {
        Start = start;
        Weeks = weeks;
    }

    public static PhaseTimeline Of(DateOnly start, int weeks) => new(start, weeks);

    public DateOnly Start { get; }

    public int Weeks { get; }

    // @BR-f05a-phase-buoi-tap-007: ngày kết thúc dự kiến = bắt đầu + 7×số tuần − 1
    public DateOnly EndDate => Start.AddDays(7 * Weeks - 1);

    /// <summary>Ngày lịch của ngày tập thứ <paramref name="index"/> (đếm từ 0).</summary>
    public DateOnly DateOfTrainingDay(int index) => Start.AddDays(index);

    /// <summary>Ngày tập thứ mấy (đếm từ 0) của ngày lịch <paramref name="day"/>; trước ngày bắt đầu → null. Ngày quá hạn vẫn có số.</summary>
    public int? TrainingDayOf(DateOnly day) => day < Start ? null : day.DayNumber - Start.DayNumber;

    /// <summary>Ngày "theo lịch gốc" của <paramref name="day"/> (= bắt đầu + ngày tập) — lịch tuần mẫu xếp buổi theo thứ của ngày này.</summary>
    public DateOnly? ScheduleDateOf(DateOnly day) => TrainingDayOf(day) is { } index ? Start.AddDays(index) : null;

    /// <summary>@BR-f05a-phase-buoi-tap-006: tuần chứa ngày <paramref name="day"/> (tuần 1 từ ngày bắt đầu); trước ngày bắt đầu → null.</summary>
    public int? WeekOf(DateOnly day) => TrainingDayOf(day) is { } index ? index / 7 + 1 : null;

    /// <summary>@BR-f05a-phase-buoi-tap-006: tuần n gồm ngày tập 7(n−1) … 7n−1.</summary>
    public PhaseWeek WeekRange(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        return new PhaseWeek(number, DateOfTrainingDay(7 * (number - 1)), DateOfTrainingDay(7 * number - 1));
    }

    public IReadOnlyList<PhaseWeek> WeekRanges() => Enumerable.Range(1, Weeks).Select(WeekRange).ToList();
}
