namespace Coaching.Application.Common;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-006: lần lưu vi phạm khoá ngoại (SQL 547) — vd. xoá bài thư viện mà dòng bài trong phase vẫn trỏ tới
/// (hai request đua qua bước kiểm "đang dùng"). IUnitOfWork ném lỗi này để use case trả lỗi nghiệp vụ (409) mà không phụ thuộc
/// EF/SqlClient. @ADR-f05b-thuc-don-chi-tieu-012: <see cref="ConstraintName"/> = tên FK bị vi phạm (vd "FK_PhaseMealItems_Foods_FoodId")
/// để use case phân biệt bài tập với thực phẩm; null khi không đọc được.
/// </summary>
public sealed class ReferenceConstraintException(Exception innerException, string? constraintName = null)
    : Exception("Dữ liệu đang được bản ghi khác tham chiếu.", innerException)
{
    public string? ConstraintName { get; } = constraintName;
}
