using System.Globalization;
using Coaching.Application.Common;

namespace Coaching.Application.Plans;

/// <summary>
/// Lỗi của soạn phase (mã + câu chữ theo bảng API Contracts của tech-design F05a). Học viên không có / của coach khác dùng
/// <see cref="Students.StudentErrors.NotFound"/> (student.not_found).
/// </summary>
public static class PhaseErrors
{
    public static readonly Error NotFound =
        new("phase.not_found", "Không tìm thấy phase.", ErrorKind.NotFound);

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
    public static readonly Error StudentEnded =
        new("phase.student_ended", "Học viên đã kết thúc coaching.", ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-008: "Trùng ngày với phase {tên} ({dd/MM}–{dd/MM})."
    public static Error Overlaps(string name, DateOnly from, DateOnly to) =>
        new("phase.overlaps",
            $"Trùng ngày với phase {name} ({from.ToString("dd/MM", CultureInfo.InvariantCulture)}–{to.ToString("dd/MM", CultureInfo.InvariantCulture)}).",
            ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-029
    public static readonly Error VersionRequired =
        new("phase.version_required", "Thiếu phiên bản phase. Tải lại phase rồi thử lại.");

    // @BR-f05a-phase-buoi-tap-029
    public static readonly Error VersionConflict =
        new("phase.version_conflict", "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.", ErrorKind.Conflict);

    // Thân lưu có phần tử null trong danh sách buổi hoặc bài
    public static readonly Error SessionsInvalid =
        new("phase.sessions_invalid", "Danh sách buổi tập không hợp lệ. Tải lại phase rồi thử lại.");

    // Thân lưu có phần tử null trong meals / items / supplements (F05b) hoặc giờ ăn không phải "HH:mm"
    public static readonly Error MenuInvalid =
        new("phase.menu_invalid", "Thực đơn không hợp lệ. Tải lại phase rồi thử lại.");

    // Bài vừa bị xoá khỏi thư viện trong lúc lưu (FK SQL 547) — cùng mã với bài ẩn/không có
    public static readonly Error ExerciseUnavailable =
        new("plan.exercise_unavailable", "Bài tập không có trong thư viện hoặc đang ẩn.");

    // @BR-f05b-thuc-don-chi-tieu-008 @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm vừa bị xoá khỏi thư viện trong lúc lưu (FK SQL 547
    // FK_…_Foods_FoodId) — cùng mã với thực phẩm ẩn/không có do Domain báo
    public static readonly Error FoodUnavailable =
        new("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn.");

    // @BR-f05a-phase-buoi-tap-030
    public static readonly Error NotDraft =
        new("phase.not_draft", "Chỉ xoá được phase Nháp.", ErrorKind.Conflict);
}
