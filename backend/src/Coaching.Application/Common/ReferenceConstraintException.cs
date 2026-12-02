namespace Coaching.Application.Common;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-006: lần lưu vi phạm khoá ngoại (SQL 547) — vd. xoá bài thư viện mà dòng bài trong phase vẫn trỏ tới
/// (hai request đua qua bước kiểm "đang dùng"). IUnitOfWork ném lỗi này để use case trả lỗi nghiệp vụ (409) mà không phụ thuộc
/// EF/SqlClient.
/// </summary>
public sealed class ReferenceConstraintException(Exception innerException)
    : Exception("Dữ liệu đang được bản ghi khác tham chiếu.", innerException);
