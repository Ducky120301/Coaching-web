using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F08: snapshot học viên / phase dựng tay cho test quy tắc thuần (Task 2 tạo; Task 3, 5 thêm).</summary>
internal static class TrackingFixtures
{
    public static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    public static PhaseSnapshot Running(DateOnly start, int weeks = 4, string name = "Phase 2") =>
        new(Guid.NewGuid(), name, PhaseStatus.Running, start, weeks, null);

    public static PhaseSnapshot Scheduled(DateOnly start, string name = "Phase 3", int weeks = 4) =>
        new(Guid.NewGuid(), name, PhaseStatus.Scheduled, start, weeks, null);

    public static PhaseSnapshot Draft(DateOnly start, string name = "Phase 3", int weeks = 4) =>
        new(Guid.NewGuid(), name, PhaseStatus.Draft, start, weeks, null);

    public static PhaseSnapshot Ended(DateOnly start, DateOnly endedOn, string name = "Phase 1", int weeks = 4) =>
        new(Guid.NewGuid(), name, PhaseStatus.Ended, start, weeks, endedOn);

    public static StudentSnapshot Student(IReadOnlyList<PhaseSnapshot>? phases = null, CoachingStatus coaching = CoachingStatus.Active,
        AccountStatus account = AccountStatus.Activated, DateOnly? pausedSince = null, string fullName = "Hoàng Minh Đức",
        string email = "hmd@gmail.com") =>
        new()
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Email = email,
            SearchKey = SearchText.Normalize($"{fullName} {email}"),
            CoachingStatus = coaching,
            AccountStatus = account,
            PausedSince = pausedSince,
            Phases = phases ?? [],
        };

    public static IReadOnlyList<CoachTaskKind> Kinds(StudentTasks tasks) => tasks.Tasks.Select(t => t.Kind).ToList();
}
