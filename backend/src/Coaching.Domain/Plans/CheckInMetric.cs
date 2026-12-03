namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: chỉ số học viên phải check-in — tập cờ, lưu cột tinyint
/// Phases.CheckInMetrics (0…31).
/// </summary>
[Flags]
public enum CheckInMetric : byte
{
    None = 0,
    Weight = 1,
    Steps = 2,
    Sleep = 4,
    Adherence = 8,
    Waist = 16,
}

/// <summary>@BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: tần suất check-in của một chỉ số.</summary>
public enum CheckInFrequency
{
    Daily,
    Weekly,
}
