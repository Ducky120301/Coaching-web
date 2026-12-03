using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>@ADR-f05b-thuc-don-chi-tieu-010: mặc định, thứ tự hiển thị, tần suất và đọc mã của chỉ số check-in.</summary>
public static class CheckInMetrics
{
    /// <summary>@BR-f05b-thuc-don-chi-tieu-046: phase mới — Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn (= 15, cũng là DEFAULT của cột).</summary>
    public const CheckInMetric Default = CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Sleep | CheckInMetric.Adherence;

    /// <summary>Mọi chỉ số hợp lệ (= 31).</summary>
    public const CheckInMetric All = Default | CheckInMetric.Waist;

    public static readonly CheckInMetric[] Order =
        [CheckInMetric.Weight, CheckInMetric.Steps, CheckInMetric.Sleep, CheckInMetric.Adherence, CheckInMetric.Waist];

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045
    public static CheckInFrequency FrequencyOf(CheckInMetric metric) =>
        metric == CheckInMetric.Waist ? CheckInFrequency.Weekly : CheckInFrequency.Daily;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-043: mảng mã ("Weight"…) → tập cờ; mã lạ/null → checkin.metric_invalid; trùng mã không sao.</summary>
    public static CheckInMetric Parse(IEnumerable<string?> codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        var result = CheckInMetric.None;
        foreach (var code in codes)
        {
            var metric = Order.FirstOrDefault(m => string.Equals(m.ToString(), code, StringComparison.Ordinal));
            if (metric == CheckInMetric.None)
                throw Invalid();
            result |= metric;
        }
        return result;
    }

    internal static DomainException Invalid() => new("checkin.metric_invalid", "Chỉ số check-in không hợp lệ.");
}
