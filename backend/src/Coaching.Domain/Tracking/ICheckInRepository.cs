namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f12-nhat-ky-checkin-006: check-in theo (học viên, ngày) — tối đa một mỗi ngày.</summary>
public interface ICheckInRepository
{
    /// <summary>Check-in của ngày, được theo dõi; không có → null.</summary>
    Task<CheckIn?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default);

    /// <summary>Check-in trong khoảng ngày (gồm hai đầu), không theo dõi; theo ngày.</summary>
    Task<IReadOnlyList<CheckIn>> ListAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default);

    void Add(CheckIn checkIn);
}
