using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: hàm thuần xếp việc cần xử lý cho MỘT học viên từ snapshot đã nạp sẵn — không truy vấn, test được bằng unit test.
/// "Hôm nay" là ngày giờ Việt Nam do handler lấy từ IClock (NFR-f08-dashboard-tien-do-003).
/// </summary>
public static class CoachTaskRules
{
    /// <summary>@BR-f08-dashboard-tien-do-001: còn từ 0 đến 7 ngày.</summary>
    public const int EndingWindowDays = 7;

    public static StudentTasks Evaluate(StudentSnapshot student, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(student);
        var phases = student.Phases;
        var running = phases.FirstOrDefault(p => p.Status == PhaseStatus.Running);
        var current = CurrentPhase(phases);
        var position = PositionOf(student, current, today);
        var tasks = new List<CoachTask>();

        // @BR-f08-dashboard-tien-do-010: học viên đã kết thúc coaching → "Không có việc", không thuộc nhóm nào (spec OQ-04)
        if (student.CoachingStatus == CoachingStatus.Ended)
            return new StudentTasks(current, position, tasks, null);

        if (running is not null)
        {
            var next = NextAfter(phases, running);
            var daysLeft = running.EndDate.DayNumber - today.DayNumber;
            // @BR-f08-dashboard-tien-do-002 @BR-f08-dashboard-tien-do-003: qua ngày kết thúc dự kiến, coach chưa kết thúc → số ngày quá hạn + phase kế tiếp
            if (daysLeft < 0)
                tasks.Add(new CoachTask(CoachTaskKind.Overdue, Days: -daysLeft, NextPhase: next));
            // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày (kể cả học viên Tạm dừng)
            else if (daysLeft <= EndingWindowDays)
                tasks.Add(new CoachTask(CoachTaskKind.Ending));
            // @BR-f08-dashboard-tien-do-004: không có phase kế tiếp (kể cả khi đã quá hạn)
            if (next is null)
                tasks.Add(new CoachTask(CoachTaskKind.NoNext));
        }
        // @BR-f08-dashboard-tien-do-005: không phase nào đang chạy, Nháp hoặc Đã lên lịch
        else if (!phases.Any(IsUpcoming))
        {
            tasks.Add(new CoachTask(phases.Count == 0 ? CoachTaskKind.NoPhase : CoachTaskKind.NoNext));
        }

        // @BR-f08-dashboard-tien-do-009
        if (student.AccountStatus == AccountStatus.PendingActivation)
            tasks.Add(new CoachTask(CoachTaskKind.Pending));

        // @BR-f08-dashboard-tien-do-010: thứ tự ưu tiên = thứ tự khai báo CoachTaskKind (OrderBy ổn định)
        return new StudentTasks(current, position, tasks.OrderBy(t => t.Kind).ToList(), null);
    }

    /// <summary>@BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013): phase đang chạy, nếu không có thì Nháp/Đã lên lịch bắt đầu sớm nhất.</summary>
    public static PhaseSnapshot? CurrentPhase(IReadOnlyList<PhaseSnapshot> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status == PhaseStatus.Running)
            ?? phases.Where(IsUpcoming).OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>Spec §1: phase kế tiếp = Nháp/Đã lên lịch có ngày bắt đầu sớm nhất sau phase đang chạy (@BR-f08-dashboard-tien-do-003).</summary>
    public static PhaseSnapshot? NextAfter(IReadOnlyList<PhaseSnapshot> phases, PhaseSnapshot running)
    {
        ArgumentNullException.ThrowIfNull(phases);
        ArgumentNullException.ThrowIfNull(running);
        return phases.Where(p => IsUpcoming(p) && p.StartDate > running.StartDate)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-017: Tạm dừng → ngày bắt đầu tạm dừng; không phase → chưa có phase; Nháp/Đã lên lịch → bắt đầu; đang chạy → quá hạn N
    /// ngày / tuần cuối kèm ngày kết thúc / tuần n kèm khoảng ngày của tuần.
    /// </summary>
    public static PhasePosition PositionOf(StudentSnapshot student, PhaseSnapshot? current, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(student);
        if (student.CoachingStatus == CoachingStatus.Paused && student.PausedSince is { } since)
            return new PhasePosition(PositionKind.Paused, Date: since);
        if (current is null)
            return new PhasePosition(PositionKind.None);
        if (current.Status != PhaseStatus.Running)
            return new PhasePosition(PositionKind.StartsOn, Date: current.StartDate);
        if (today > current.EndDate)
            return new PhasePosition(PositionKind.Overdue, Days: today.DayNumber - current.EndDate.DayNumber);

        var week = Math.Max(0, today.DayNumber - current.StartDate.DayNumber) / 7 + 1;
        if (week >= current.Weeks)
            return new PhasePosition(PositionKind.LastWeek, current.Weeks, current.Weeks, Date: current.EndDate);
        var from = current.StartDate.AddDays(7 * (week - 1));
        return new PhasePosition(PositionKind.Week, week, current.Weeks, from, from.AddDays(6));
    }

    private static bool IsUpcoming(PhaseSnapshot phase) => phase.Status is PhaseStatus.Draft or PhaseStatus.Scheduled;
}
