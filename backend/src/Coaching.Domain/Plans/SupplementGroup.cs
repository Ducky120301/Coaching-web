using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>@BR-f05b-thuc-don-chi-tieu-030 @ADR-f05b-thuc-don-chi-tieu-011: Pre-workout, Post-workout, Vitamin, Vi chất.</summary>
public enum SupplementGroup
{
    PreWorkout,
    PostWorkout,
    Vitamin,
    Micronutrient,
}

/// <summary>Ngày áp dụng của thực phẩm bổ sung — suy ra từ nhóm, không lưu (@ADR-f05b-thuc-don-chi-tieu-011).</summary>
public enum SupplementSchedule
{
    TrainingDays,
    EveryDay,
}

public static class SupplementGroups
{
    // @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
    public static SupplementSchedule ScheduleOf(SupplementGroup group) => group switch
    {
        SupplementGroup.PreWorkout or SupplementGroup.PostWorkout => SupplementSchedule.TrainingDays,
        _ => SupplementSchedule.EveryDay,
    };

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-030 OQ-18: bắt buộc; chỉ nhận đúng tên enum (phân biệt hoa thường — không nhận số hay tổ hợp cờ).
    /// </summary>
    internal static SupplementGroup Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("supplement.group_required", "Chọn nhóm thực phẩm bổ sung.");
        if (!Enum.GetNames<SupplementGroup>().Contains(code, StringComparer.Ordinal))
            throw new DomainException("supplement.group_invalid", "Nhóm thực phẩm bổ sung không hợp lệ.");
        return Enum.Parse<SupplementGroup>(code);
    }
}
