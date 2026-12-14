using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>ISessionLogRepository trong bộ nhớ (F12): nhật ký theo (học viên, ngày); set quá khứ dựng từ Sets của log có Date &lt; before.</summary>
internal sealed class FakeSessionLogRepository : ISessionLogRepository
{
    public List<SessionLog> Logs { get; } = [];

    public Task<SessionLog?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default) => GetAsync(studentId, date, ct);

    public Task<SessionLog?> GetAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        Task.FromResult(Logs.FirstOrDefault(l => l.StudentId == studentId && l.Date == date));

    public Task<IReadOnlyList<PastSet>> ListPastSetsAsync(Guid studentId, DateOnly before, IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PastSet>>(Logs.Where(l => l.StudentId == studentId && l.Date < before)
            .SelectMany(l => l.Sets.Where(s => exerciseIds.Contains(s.ExerciseId)).Select(s => new PastSet(s.ExerciseId, l.Date, s.Position, s.Kg, s.Reps)))
            .ToList());

    public Task<IReadOnlyList<SessionLog>> ListBetweenAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionLog>>(Logs.Where(l => l.StudentId == studentId && l.Date >= from && l.Date <= to).OrderBy(l => l.Date).ToList());

    public void Add(SessionLog log) => Logs.Add(log);
}
