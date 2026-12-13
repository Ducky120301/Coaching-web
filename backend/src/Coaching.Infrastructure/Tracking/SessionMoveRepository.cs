using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f11-hom-nay-lich-dinh-duong-004: ghi SessionMoves (UX_SessionMoves_PhaseId_FromDate — một dòng mỗi ngày gốc).</summary>
internal sealed class SessionMoveRepository(AppDbContext db) : ISessionMoveRepository
{
    public async Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default) =>
        await db.SessionMoves
            .Where(m => m.PhaseId == phaseId)
            .OrderBy(m => m.FromDate)
            .ToListAsync(ct);

    public void Add(SessionMove move) => db.SessionMoves.Add(move);

    public void Remove(SessionMove move) => db.SessionMoves.Remove(move);

    // @ADR-f11-hom-nay-lich-dinh-duong-006: ExecuteDelete chạy trong transaction hiện tại của DbContext (lệnh tạm dừng bị từ chối → rollback)
    public Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default) =>
        db.SessionMoves
            .Where(m => m.PhaseId == phaseId && (m.FromDate >= day || m.ToDate >= day))
            .ExecuteDeleteAsync(ct);
}
