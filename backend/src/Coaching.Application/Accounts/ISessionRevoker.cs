namespace Coaching.Application.Accounts;

/// <summary>
/// @ADR-f01-p1-tai-khoan-hoc-vien-009: kết thúc mọi phiên (thu hồi mọi refresh token còn sống) của tài khoản sau khi đặt lại mật khẩu.
/// Access token còn sống tối đa 15 phút (F00); lần làm mới kế tiếp bị từ chối.
/// </summary>
public interface ISessionRevoker
{
    Task RevokeAllAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f01-p1-tai-khoan-hoc-vien-028: coach kết thúc coaching → thu hồi mọi phiên của học viên (chạy trong transaction hiện tại).
    /// Access token đang có còn dùng được tối đa 15 phút (F00) — chấp nhận, không kiểm DB ở mỗi request.
    /// Học viên vẫn đăng nhập lại được (chỉ đọc lịch sử) — rule này không chặn đăng nhập / gia hạn / Quên mật khẩu.
    /// </summary>
    Task RevokeAllOnCoachingEndedAsync(Guid userId, CancellationToken ct = default);
}
