using Coaching.Application.Common;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05c-nhan-ban-phase-006 @ADR-f05b-thuc-don-chi-tieu-012: lần ghi phase (lưu nháp, nhân bản) vi phạm khoá ngoại (SQL 547) vì
/// bài / thực phẩm bị xoá khỏi thư viện giữa lúc đọc và lúc ghi → lỗi nghiệp vụ 400, lần ghi bị huỷ trọn (NFR-f05c-nhan-ban-phase-004).
/// </summary>
internal static class PhaseWriteErrors
{
    public static Error FromReferenceConstraint(ReferenceConstraintException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        // FK_PhaseMealItems_Foods_FoodId / FK_PhaseOriginalMealItems_Foods_FoodId → thực phẩm; còn lại (bài tập, không đọc được tên) → bài tập
        return e.ConstraintName?.EndsWith("_Foods_FoodId", StringComparison.Ordinal) == true
            ? PhaseErrors.FoodUnavailable
            : PhaseErrors.ExerciseUnavailable;
    }
}
