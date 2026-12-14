namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f12-nhat-ky-checkin-003: đọc / khoá / ghi nhật ký buổi của một học viên theo ngày. Không kiểm quyền — lệnh gọi đã lọc theo học viên.</summary>
public interface ISessionLogRepository
{
    /// <summary>@ADR-f12-nhat-ky-checkin-003: nhật ký của ngày — được theo dõi, khoá dòng (UPDLOCK, ROWLOCK) trong transaction của lệnh, kèm Exercises + Sets; không có → null.</summary>
    Task<SessionLog?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default);

    /// <summary>Nhật ký của ngày, không theo dõi, kèm Exercises + Sets.</summary>
    Task<SessionLog?> GetAsync(Guid studentId, DateOnly date, CancellationToken ct = default);

    /// <summary>@BR-f12-nhat-ky-checkin-025: mọi set trước ngày <paramref name="before"/> của các bài thư viện (mọi phase) — để tìm lần tập trước.</summary>
    Task<IReadOnlyList<PastSet>> ListPastSetsAsync(Guid studentId, DateOnly before, IReadOnlyCollection<Guid> exerciseIds, CancellationToken ct = default);

    /// <summary>Nhật ký trong khoảng ngày (gồm hai đầu), không theo dõi, không kèm set; theo ngày.</summary>
    Task<IReadOnlyList<SessionLog>> ListBetweenAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default);

    void Add(SessionLog log);
}
