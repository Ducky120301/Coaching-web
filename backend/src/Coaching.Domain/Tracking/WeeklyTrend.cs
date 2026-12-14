using System.Globalization;

namespace Coaching.Domain.Tracking;

/// <summary>Một tuần của biểu đồ: số phase (BR-f13-tien-do-hoc-vien-013), số tuần, ngày đầu tuần; giá trị đã làm tròn, null = không có giá trị.</summary>
public sealed record TrendWeek(int PhaseNumber, int Week, DateOnly From, decimal? Weight, decimal? Steps, decimal? Sleep)
{
    public decimal? ValueOf(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => Weight,
        TrackedMetric.Steps => Steps,
        TrackedMetric.Sleep => Sleep,
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Biểu đồ học viên chỉ có cân nặng, bước, giấc ngủ."),
    };
}

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-003: xu hướng tuần phía học viên — dựng trên PhaseProgress của F08 (PhaseProgressLoader), không tự tính trung bình
/// (NFR-f13-tien-do-hoc-vien-003). Làm tròn + câu nhận xét ghép ở đây (định dạng vi-VN cố định, không phụ thuộc ICU của máy chủ).
/// </summary>
public sealed class WeeklyTrend
{
    public const int MaxWeeks = 6;

    private static readonly NumberFormatInfo Vi = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = ".", NumberGroupSizes = [3] };

    private WeeklyTrend(IReadOnlyList<TrendWeek> weeks) => Weeks = weeks;

    public IReadOnlyList<TrendWeek> Weeks { get; }

    /// <summary>Mỗi phần tử: số "Phase n" (ProgramPhases) + tiến độ phase đó. Thứ tự vào không quan trọng.</summary>
    public static WeeklyTrend Of(IReadOnlyList<(int PhaseNumber, PhaseProgress Progress)> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        // @BR-f13-tien-do-hoc-vien-010: mọi tuần đã bắt đầu (PhaseProgressCalculator đã gồm tuần đang dở + tuần quá hạn), theo thời gian, 6 tuần cuối
        var weeks = phases
            .SelectMany(x => x.Progress.Weeks.Select(w => new TrendWeek(x.PhaseNumber, w.Number, w.From,
                // @BR-f13-tien-do-hoc-vien-011 @BR-f13-tien-do-hoc-vien-015: trung bình tuần F08, làm tròn cân/ngủ 1 số lẻ, bước số nguyên
                Round(AverageOf(w, TrackedMetric.Weight), 1), Round(AverageOf(w, TrackedMetric.Steps), 0), Round(AverageOf(w, TrackedMetric.Sleep), 1))))
            .OrderBy(w => w.From)
            .ThenBy(w => w.PhaseNumber)
            .ToList();
        return new WeeklyTrend(weeks.Skip(Math.Max(0, weeks.Count - MaxWeeks)).ToList());
    }

    /// <summary>
    /// @BR-f13-tien-do-hoc-vien-014: chênh lệch (trên giá trị đã làm tròn) giữa tuần có giá trị sớm nhất và muộn nhất, kèm số tuần cách nhau (theo vị trí
    /// trong biểu đồ); &lt; 2 tuần có giá trị → null. Không đánh giá.
    /// </summary>
    public string? Remark(TrackedMetric metric)
    {
        var valued = Weeks.Select((w, i) => (Index: i, Value: w.ValueOf(metric))).Where(x => x.Value is not null).ToList();
        if (valued.Count < 2)
            return null;
        var diff = valued[^1].Value!.Value - valued[0].Value!.Value;
        var tail = $"so với {valued[^1].Index - valued[0].Index} tuần trước.";
        if (diff == 0)
            return $"Không đổi {tail}";
        return $"{(diff < 0 ? "Giảm" : "Tăng")} {Format(Math.Abs(diff), metric)} {Unit(metric)} {tail}";
    }

    // @BR-f13-tien-do-hoc-vien-012: phase không theo dõi chỉ số → không có MetricProgress → null (tuần vẫn giữ chỗ)
    private static decimal? AverageOf(WeekProgress week, TrackedMetric metric) =>
        week.Metrics.FirstOrDefault(m => m.Metric == metric)?.Average;

    private static decimal? Round(decimal? value, int decimals) =>
        value is { } v ? Math.Round(v, decimals, MidpointRounding.AwayFromZero) : null;

    private static string Format(decimal value, TrackedMetric metric) =>
        metric == TrackedMetric.Steps ? value.ToString("#,0", Vi) : value.ToString("#,0.0", Vi);

    private static string Unit(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => "kg",
        TrackedMetric.Steps => "bước",
        TrackedMetric.Sleep => "giờ",
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Biểu đồ học viên chỉ có cân nặng, bước, giấc ngủ."),
    };
}
