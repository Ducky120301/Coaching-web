namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-004: phần meta của một phiên bản (không có Content, lý do, người tạo) — đọc bằng projection cho mốc thay đổi giáo án phía
/// học viên.
/// </summary>
public sealed record PhaseVersionInfo(Guid PhaseId, int Number, DateOnly EffectiveDate, IReadOnlyList<string> Changes, PhaseVersionStatus Status,
    DateTimeOffset CreatedAt);
