using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F09 spec §1: Phase 2 bắt đầu thứ Ba 10/11/2026, 4 tuần; tuần 2 = 17–23/11. Weekday 0 = Thứ Hai … 6 = Chủ nhật.</summary>
internal static class ReviewFixtures
{
    public static readonly (string Name, int Weekday)[] Schedule =
        [("Pull", 1), ("Push", 2), ("Posterior", 3), ("Pull 2", 5), ("Push 2", 6)];

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public static DateTimeOffset Vn(DateOnly day, int hour, int minute = 0, int second = 0, int ms = 0) =>
        new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, minute, second)), TimeSpan.FromHours(7)).AddMilliseconds(ms);

    public static Phase Phase2(params (string Name, int Weekday)[] sessions)
    {
        var plan = sessions.Length == 0 ? Schedule : sessions;
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, plan.Length, "Phase 2"),
            plan.Select(s => (s.Name, (int?)s.Weekday, 2)).ToArray());
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false, Vn(D(11, 9), 8), Guid.NewGuid());
        return phase;
    }
}
