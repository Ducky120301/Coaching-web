using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Plans;

/// <summary>@ADR-f11-hom-nay-lich-dinh-duong-004 @ADR-f11-hom-nay-lich-dinh-duong-006: lần dời giả — ghi lại Add/Remove/RemoveFromAsync.</summary>
internal sealed class FakeSessionMoveRepository : ISessionMoveRepository
{
    public List<SessionMove> Moves { get; } = [];

    public List<SessionMove> Added { get; } = [];

    public List<SessionMove> Removed { get; } = [];

    public List<(Guid PhaseId, DateOnly Day)> RemovedFrom { get; } = [];

    public Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionMove>>(Moves.Where(m => m.PhaseId == phaseId).OrderBy(m => m.FromDate).ToList());

    public void Add(SessionMove move)
    {
        Added.Add(move);
        Moves.Add(move);
    }

    public void Remove(SessionMove move)
    {
        Removed.Add(move);
        Moves.Remove(move);
    }

    public Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default)
    {
        RemovedFrom.Add((phaseId, day));
        return Task.FromResult(Moves.RemoveAll(m => m.PhaseId == phaseId && (m.FromDate >= day || m.ToDate >= day)));
    }
}
