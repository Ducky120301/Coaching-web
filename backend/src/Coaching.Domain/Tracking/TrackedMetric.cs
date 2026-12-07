using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Chỉ số check-in hiển thị trong tiến độ — cờ Tuân thủ của phase tách thành tuân thủ tập và tuân thủ ăn.</summary>
public enum TrackedMetric
{
    Weight,
    Steps,
    Sleep,
    TrainingAdherence,
    DietAdherence,
    Waist,
}

public static class TrackedMetrics
{
    /// <summary>@BR-f08-dashboard-tien-do-025: chỉ số phase theo dõi, theo thứ tự hiển thị; không theo dõi → không có.</summary>
    public static IReadOnlyList<TrackedMetric> Of(CheckInMetric metrics)
    {
        var result = new List<TrackedMetric>(6);
        if (metrics.HasFlag(CheckInMetric.Weight))
            result.Add(TrackedMetric.Weight);
        if (metrics.HasFlag(CheckInMetric.Steps))
            result.Add(TrackedMetric.Steps);
        if (metrics.HasFlag(CheckInMetric.Sleep))
            result.Add(TrackedMetric.Sleep);
        if (metrics.HasFlag(CheckInMetric.Adherence))
        {
            result.Add(TrackedMetric.TrainingAdherence);
            result.Add(TrackedMetric.DietAdherence);
        }
        if (metrics.HasFlag(CheckInMetric.Waist))
            result.Add(TrackedMetric.Waist);
        return result;
    }

    public static decimal? ValueOf(CheckIn checkIn, TrackedMetric metric)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        return metric switch
        {
            TrackedMetric.Weight => checkIn.WeightKg,
            TrackedMetric.Steps => checkIn.Steps,
            TrackedMetric.Sleep => checkIn.SleepHours,
            TrackedMetric.TrainingAdherence => checkIn.TrainingAdherence,
            TrackedMetric.DietAdherence => checkIn.DietAdherence,
            TrackedMetric.Waist => checkIn.WaistCm,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, null),
        };
    }

    public static string Code(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => "weight",
        TrackedMetric.Steps => "steps",
        TrackedMetric.Sleep => "sleep",
        TrackedMetric.TrainingAdherence => "trainingAdherence",
        TrackedMetric.DietAdherence => "dietAdherence",
        TrackedMetric.Waist => "waist",
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, null),
    };
}
