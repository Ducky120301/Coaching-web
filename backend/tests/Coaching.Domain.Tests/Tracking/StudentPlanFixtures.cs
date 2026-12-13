using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// F11: phase mẫu của spec — Phase 1 bắt đầu thứ Hai 30/11/2026, 4 tuần (kết thúc dự kiến 27/12), lịch tuần Push thứ Hai, Pull thứ Ba, Legs thứ Năm,
/// Upper thứ Bảy, mỗi buổi 1 bài "Bench press" (<see cref="PhaseFixtures.Snapshot"/>). Phát hành ngày bắt đầu → Đang chạy kèm Bản 1.
/// </summary>
internal static class StudentPlanFixtures
{
    public static readonly Guid Coach = Guid.NewGuid();

    public static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    public static DateTimeOffset Now(DateOnly day) => new(day.ToDateTime(new TimeOnly(8, 0)), TimeSpan.FromHours(7));

    public static Phase Running(DateOnly? start = null, int weeks = 4)
    {
        var begin = start ?? D(11, 30);
        return Publish(PhaseFixtures.WithSessions(PhaseFixtures.Draft(begin, weeks, 4, "Phase 1"),
            ("Push", 0, 1), ("Pull", 1, 1), ("Legs", 3, 1), ("Upper", 5, 1)), begin);
    }

    /// <summary>Phase 1 Đang chạy từ <paramref name="start"/>, 4 tuần, lịch tuần là <paramref name="sessions"/> (0 = thứ Hai … 6 = Chủ nhật).</summary>
    public static Phase Running(DateOnly start, params (string Name, int Weekday)[] sessions) =>
        Publish(PhaseFixtures.WithSessions(PhaseFixtures.Draft(start, 4, sessions.Length, "Phase 1"),
            sessions.Select(s => (s.Name, (int?)s.Weekday, 1)).ToArray()), start);

    /// <summary>Phiên bản mới có hiệu lực <paramref name="effective"/>, tạo "hôm nay" <paramref name="today"/> (chờ nếu sau hôm nay).</summary>
    public static PhaseVersion Version(Phase phase, DateOnly effective, Func<PhaseContent, PhaseContent> change, DateOnly today) =>
        phase.CreateVersion(change(phase.CaptureContent()), effective, "đổi lịch tuần", today, Coach, Now(today));

    public static PhaseContent Rename(PhaseContent content, int weekday, string name) =>
        content with { Sessions = content.Sessions.Select(s => s.Weekday == weekday ? s with { Name = name } : s).ToList() };

    public static PhaseContent RenameExercise(PhaseContent content, int weekday, string exerciseName) =>
        content with
        {
            Sessions = content.Sessions
                .Select(s => s.Weekday == weekday
                    ? s with { Exercises = s.Exercises.Select(e => e with { Snapshot = e.Snapshot with { Name = exerciseName } }).ToList() }
                    : s)
                .ToList(),
        };

    public static string? NameOn(StudentSchedule schedule, DateOnly day) => schedule.SessionsOn(day).SingleOrDefault()?.Content.Name;

    private static Phase Publish(Phase phase, DateOnly start)
    {
        phase.Publish(start, programHasRunning: false, startToday: false, Now(start), Coach);
        return phase;
    }
}
