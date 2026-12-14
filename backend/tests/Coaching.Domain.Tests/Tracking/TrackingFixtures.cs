using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F08: snapshot học viên / phase dựng tay cho test quy tắc thuần (Task 2 tạo; Task 3, 5 thêm).</summary>
internal static class TrackingFixtures
{
    public static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    /// <summary>Thời điểm <paramref name="hour"/> giờ ngày <paramref name="day"/> theo giờ Việt Nam.</summary>
    public static DateTimeOffset Vn(DateOnly day, int hour = 8) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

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

    /// <summary>Lịch cố định của <paramref name="phase"/>: buổi theo thứ, chỉ số theo dõi, dời buổi; ngày cuối theo <see cref="PlannedSchedule.LastDayOf"/>.</summary>
    public static PlannedSchedule Fixed(PhaseSnapshot phase, CheckInMetric metrics, IReadOnlyList<(string Name, int Weekday)> sessions, DateOnly today,
        IReadOnlyList<SessionMove>? moves = null) =>
        PlannedSchedule.Fixed(phase.Id, phase.StartDate, PlannedSchedule.LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today),
            new PlanContent(sessions.Select(s => new WeeklySession(s.Weekday, s.Name)).ToList(), metrics, ActivityTargets.Empty), moves ?? Array.Empty<SessionMove>());

    /// <summary>
    /// Học viên có phase đang chạy <paramref name="running"/> kèm dữ liệu theo dõi hai ngày qua; <paramref name="reviews"/> = tuần review Đã nộp của
    /// phase đó, nộp lần lượt theo thứ tự trong danh sách.
    /// </summary>
    public static StudentSnapshot Tracked(PhaseSnapshot running, PlannedSchedule schedule, IEnumerable<DateOnly>? checkIns = null,
        IEnumerable<DateOnly>? logged = null, IReadOnlyList<int>? reviews = null, CoachingStatus coaching = CoachingStatus.Active,
        IReadOnlyList<PhaseSnapshot>? others = null) =>
        Student([running, .. others ?? Array.Empty<PhaseSnapshot>()], coaching, pausedSince: coaching == CoachingStatus.Paused ? D(12, 1) : null) with
        {
            RunningSchedule = schedule,
            CheckInDays = (checkIns ?? Enumerable.Empty<DateOnly>()).ToHashSet(),
            LoggedDays = (logged ?? Enumerable.Empty<DateOnly>()).ToHashSet(),
            SubmittedReviews = (reviews ?? Array.Empty<int>()).Select((week, i) => new PendingReview(running.Id, week, Vn(D(11, 1)).AddHours(i))).ToList(),
        };
}
