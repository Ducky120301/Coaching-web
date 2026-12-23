using Coaching.Application.Common;

namespace Coaching.Application.Plans.Import;

/// <summary>Mã lỗi planimport.* (tech-design F15 API Contracts) — theo mẫu ImportErrors F02. Lỗi cả file → không tạo gì (400).</summary>
public static class PlanImportErrors
{
    // @BR-f15-import-giao-an-claude-001
    public static readonly Error FileInvalid = new("planimport.file_invalid", "Không phải file giáo án Claude.");

    // @BR-f15-import-giao-an-claude-002
    public static readonly Error FileTooLarge = new("planimport.file_too_large", "File vượt giới hạn 5 MB.");

    // @ADR-f15-import-giao-an-claude-004: phần "decisions" của multipart không phải JSON quyết định đọc được
    public static readonly Error DecisionsInvalid =
        new("planimport.decisions_invalid", "Không đọc được lựa chọn import. Tải lại trang rồi thử lại.");

    // @BR-f15-import-giao-an-claude-006
    public static readonly Error NoPhaseSelected = new("planimport.no_phase_selected", "Chọn ít nhất một phase để import.");

    // @BR-f15-import-giao-an-claude-008
    public static readonly Error StartRequired = new("planimport.start_required", "Chọn ngày bắt đầu phase đầu.");

    /// <summary>@BR-f15-import-giao-an-claude-029: extensions unmatched (khoá tên chưa khớp), pending (id vấn đề chưa xác nhận).</summary>
    public static Error Unresolved(IReadOnlyList<string> unmatched, IReadOnlyList<string> pending) =>
        new("planimport.unresolved", "Còn tên chưa khớp thư viện hoặc giá trị chưa xác nhận. Xử lý hết rồi tạo lại.", ErrorKind.Validation,
            new Dictionary<string, object?> { ["unmatched"] = unmatched, ["pending"] = pending });

    /// <summary>@BR-f15-import-giao-an-claude-030: extension items — mọi bài / thực phẩm không còn đang hiện.</summary>
    public static Error LibraryChanged(IReadOnlyList<PlanImportLibraryItemDto> items) =>
        new("planimport.library_changed", "Có bài tập hoặc thực phẩm không còn trong thư viện.", ErrorKind.Validation,
            new Dictionary<string, object?> { ["items"] = items });

    /// <summary>@BR-f15-import-giao-an-claude-031: extension violations — mọi vi phạm ràng buộc nội dung.</summary>
    public static Error InvalidContent(IReadOnlyList<PlanImportViolationDto> violations) =>
        new("planimport.invalid_content", "Phase trong file vi phạm ràng buộc soạn phase.", ErrorKind.Validation,
            new Dictionary<string, object?> { ["violations"] = violations });

    /// <summary>@BR-f15-import-giao-an-claude-003: extensions phase (thứ tự 1..n trong file), phaseName, reason.</summary>
    public static Error PhaseIncomplete(int phase, string? phaseName, string reason)
    {
        var name = phaseName?.Trim();
        var message = string.IsNullOrEmpty(name)
            ? $"Phase thứ {phase} trong file {reason}."
            : $"Phase \"{name}\" trong file {reason}.";
        return new Error("planimport.phase_incomplete", message, ErrorKind.Validation,
            new Dictionary<string, object?> { ["phase"] = phase, ["phaseName"] = name, ["reason"] = reason });
    }
}

/// <summary>@BR-f15-import-giao-an-claude-003: lý do phase trong file thiếu phần bắt buộc (câu đặt sau "Phase … trong file").</summary>
public static class PhaseIncompleteReasons
{
    public const string Name = "thiếu tên";
    public const string Weeks = "thiếu số tuần";
    public const string SessionsPerWeek = "thiếu số buổi mỗi tuần";
    public const string Schedule = "thiếu lịch tuần";
    public const string ScheduleDays = "có lịch tuần không đủ 7 ngày";
    public const string Sessions = "thiếu danh sách buổi";
    public const string UnknownSession = "có lịch tuần trỏ tới buổi không tồn tại";
    public const string EmptyEntry = "có mục trống trong danh sách bài, bữa, món hoặc thực phẩm bổ sung";
}
