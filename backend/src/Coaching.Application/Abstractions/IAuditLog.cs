namespace Coaching.Application.Abstractions;

/// <summary>
/// Ghi vết thao tác quan trọng (BR-42): phát hành, đổi trạng thái phase, sửa chỉ tiêu,
/// gửi phản hồi, đổi trạng thái coaching. Người thực hiện lấy từ <see cref="ICurrentUser"/>.
/// Bản ghi được thêm vào unit of work hiện tại và lưu cùng thay đổi nghiệp vụ.
/// </summary>
public interface IAuditLog
{
    void Record(string action, string entityType, string entityId, string? details = null);

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-007: ghi vết do Hệ thống thực hiện (job nền, tự chuyển khi đọc) — ActorUserId/ActorEmail = null.
    /// Quy ước: actor null = "Hệ thống"; chỉ method này được ghi actor null.
    /// </summary>
    void RecordSystem(string action, string entityType, string entityId, string? details = null);
}
