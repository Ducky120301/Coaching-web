using Coaching.Application.Tracking;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Tracking;

/// <summary>F08: snapshot dashboard giả — trả nguyên danh sách, ghi lại coach/ngày được hỏi.</summary>
internal sealed class FakeSnapshotReader : IDashboardSnapshotReader
{
    public List<StudentSnapshot> Students { get; } = [];

    public List<(Guid CoachId, DateOnly Today)> Calls { get; } = [];

    public Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default)
    {
        Calls.Add((coachId, today));
        return Task.FromResult<IReadOnlyList<StudentSnapshot>>(Students.ToList());
    }
}
