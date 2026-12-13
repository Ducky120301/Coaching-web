namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-004: ghi lần dời buổi (bảng SessionMoves). Đọc chỉ-đọc cho tiến độ / lịch vẫn qua ITrackingRepository. Không kiểm
/// quyền — lệnh gọi đã kiểm phase thuộc học viên / coach và đã khoá chương trình.
/// </summary>
public interface ISessionMoveRepository
{
    /// <summary>Mọi lần dời của phase, được theo dõi để sửa ngày mới hoặc xoá; theo ngày gốc.</summary>
    Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default);

    void Add(SessionMove move);

    void Remove(SessionMove move);

    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-006: xoá ngay (trong transaction đang mở) các lần dời có ngày gốc hoặc ngày mới từ <paramref name="day"/> trở
    /// đi; trả số dòng đã xoá.
    /// </summary>
    Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default);
}
