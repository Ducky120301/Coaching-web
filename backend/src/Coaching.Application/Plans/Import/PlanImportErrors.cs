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
}
