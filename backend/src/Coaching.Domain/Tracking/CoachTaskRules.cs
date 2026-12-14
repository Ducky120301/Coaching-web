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
        // @BR-f10-chuyen-phase-031: "Sắp hết phase" / "Phase quá hạn" / thiếu log chỉ xét phase Đang chạy — phase Tạm dừng không vào các nhóm này
        var running = phases.FirstOrDefault(p => p.Status == PhaseStatus.Running);
        var current = CurrentPhase(phases);
        var position = PositionOf(student, current, today);
        var lastActivity = LastActivityOf(student);
        var tasks = new List<CoachTask>();

        // @BR-f08-dashboard-tien-do-010: học viên đã kết thúc coaching → "Không có việc", không thuộc nhóm nào (spec OQ-04)
        if (student.CoachingStatus == CoachingStatus.Ended)
            return new StudentTasks(current, position, tasks, lastActivity);

        // @BR-f08-dashboard-tien-do-008 @BR-f09-review-tuan-057 @BR-f09-review-tuan-058: một việc cho mọi review Đã nộp, không gộp tuần cùng số của hai
        // phase; đích = review nộp sớm nhất
        if (student.SubmittedReviews.Count > 0)
        {
            var ordered = student.SubmittedReviews.OrderBy(r => r.SubmittedAt).ToList();
            tasks.Add(new CoachTask(CoachTaskKind.Review, Weeks: ordered.Select(r => r.Week).ToList(),
                Review: new ReviewRef(ordered[0].PhaseId, ordered[0].Week)));
        }

        if (running is not null)
        {
            var next = NextAfter(phases, running);
            var daysLeft = running.EndDate.DayNumber - today.DayNumber;
            // @BR-f08-dashboard-tien-do-002 @BR-f08-dashboard-tien-do-003: qua ngày kết thúc dự kiến, coach chưa kết thúc → số ngày quá hạn + phase kế tiếp
            if (daysLeft < 0)
                tasks.Add(new CoachTask(CoachTaskKind.Overdue, Days: -daysLeft, NextPhase: next));
            // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày (kể cả học viên Tạm dừng). @BR-f10-chuyen-phase-032: số ngày còn lại theo ngày kết thúc dự kiến
            // sau mọi lần gia hạn và tạm dừng (PhaseSnapshot.EndDate)
            else if (daysLeft <= EndingWindowDays)
                tasks.Add(new CoachTask(CoachTaskKind.Ending, Days: daysLeft));
            // @BR-f08-dashboard-tien-do-004: không có phase kế tiếp (kể cả khi đã quá hạn)
            if (next is null)
                tasks.Add(new CoachTask(CoachTaskKind.NoNext));

            // @BR-f08-dashboard-tien-do-006 @BR-f08-dashboard-tien-do-007: chỉ học viên Đang coaching (Tạm dừng thì không — OQ-04); xét hôm kia và hôm qua,
            // ngày nằm trong phase (ngày quá hạn vẫn thuộc phase — BR-f08-dashboard-tien-do-029); hôm nay không xét
            if (student.CoachingStatus == CoachingStatus.Active && student.RunningSchedule is { } schedule)
            {
                DateOnly[] days = [today.AddDays(-2), today.AddDays(-1)];
                var missingCheckIns = days.Count(d => schedule.DailyMetricsOn(d) != CheckInMetric.None && !student.CheckInDays.Contains(d));
                if (missingCheckIns > 0)
                    tasks.Add(new CoachTask(CoachTaskKind.MissingCheckIn, Days: missingCheckIns));
                // @ADR-f08-dashboard-tien-do-002: buổi dự kiến khớp nhật ký theo ngày (buổi dời xét theo ngày mới)
                var missingLogs = schedule.Sessions(days[0], days[1]).Count(s => !student.LoggedDays.Contains(s.Date));
                if (missingLogs > 0)
                    tasks.Add(new CoachTask(CoachTaskKind.MissingLog, Sessions: missingLogs));
            }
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
        return new StudentTasks(current, position, tasks.OrderBy(t => t.Kind).ToList(), lastActivity);
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-016: tài khoản chưa kích hoạt → lần gửi thông tin đăng nhập gần nhất; còn lại → hành động mới nhất do chính học viên làm
    /// (hành động của coach không tính). Không có → null ("Chưa có hoạt động").
    /// </summary>
    public static StudentAction? LastActivityOf(StudentSnapshot student)
    {
        ArgumentNullException.ThrowIfNull(student);
        if (student.AccountStatus == AccountStatus.PendingActivation)
            return student.CredentialsSentAt is { } sent ? new StudentAction(StudentActionKind.CredentialsSent, sent) : null;
        return student.LastAction;
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013) @BR-f10-chuyen-phase-031: phase sống (Đang chạy hoặc Tạm dừng), nếu không có thì Nháp/Đã
    /// lên lịch bắt đầu sớm nhất.
    /// </summary>
    public static PhaseSnapshot? CurrentPhase(IReadOnlyList<PhaseSnapshot> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status.IsLive())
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
        // @BR-f10-chuyen-phase-031: phase Tạm dừng → "Tạm dừng từ dd/MM" (ngày tạm dừng phase — cùng câu với học viên tạm dừng coaching); không tính tuần
        if (current.Status == PhaseStatus.Paused)
            return new PhasePosition(PositionKind.Paused, Date: current.PausedSince);
        if (current.Status != PhaseStatus.Running)
            return new PhasePosition(PositionKind.StartsOn, Date: current.StartDate);
        if (today > current.EndDate)
            return new PhasePosition(PositionKind.Overdue, Days: today.DayNumber - current.EndDate.DayNumber);

        // @ADR-f10-chuyen-phase-002: tuần theo lịch phase (trước ngày bắt đầu → tuần 1)
        var timeline = current.Timeline;
        var week = timeline.WeekOf(today) ?? 1;
        if (week >= current.Weeks)
            return new PhasePosition(PositionKind.LastWeek, current.Weeks, current.Weeks, Date: current.EndDate);
        var range = timeline.WeekRange(week);
        return new PhasePosition(PositionKind.Week, week, current.Weeks, range.Start, range.End);
    }

    private static bool IsUpcoming(PhaseSnapshot phase) => phase.Status is PhaseStatus.Draft or PhaseStatus.Scheduled;
}
