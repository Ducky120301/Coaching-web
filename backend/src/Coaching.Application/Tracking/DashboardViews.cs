using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-006: Domain (việc, vị trí) → mã + tham số của API; khoá nhóm; trạng thái một dòng.</summary>
public static class DashboardViews
{
    public static readonly IReadOnlyList<string> GroupKeys = ["all", "review", "overdue", "missing", "ending", "noNext", "pending"];

    public static string GroupKey(CoachTaskGroup group) => group switch
    {
        CoachTaskGroup.Review => "review",
        CoachTaskGroup.Overdue => "overdue",
        CoachTaskGroup.Missing => "missing",
        CoachTaskGroup.Ending => "ending",
        CoachTaskGroup.NoNext => "noNext",
        CoachTaskGroup.Pending => "pending",
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
    };

    /// <summary>Một trạng thái mỗi dòng: Đã kết thúc → Tạm dừng → Chờ kích hoạt → Đang coaching (badge + bộ lọc BR-f08-dashboard-tien-do-012).</summary>
    public static string StatusOf(StudentSnapshot student)
    {
        ArgumentNullException.ThrowIfNull(student);
        return student.CoachingStatus switch
        {
            CoachingStatus.Ended => "ended",
            CoachingStatus.Paused => "paused",
            _ => student.AccountStatus == AccountStatus.PendingActivation ? "pending" : "active",
        };
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-015: mỗi nhóm đếm học viên có ít nhất một việc thuộc nhóm; "Tất cả" đếm mỗi học viên một lần.
    /// </summary>
    public static IReadOnlyList<DashboardGroupDto> Groups(IReadOnlyCollection<StudentTasks> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return GroupKeys
            .Select(key => new DashboardGroupDto(key,
                key == "all" ? rows.Count : rows.Count(r => r.Tasks.Any(t => GroupKey(t.Group) == key))))
            .ToList();
    }

    /// <summary>Thứ tự dòng: việc ưu tiên cao nhất trước (BR-f08-dashboard-tien-do-010), không việc cuối; cùng mức theo tên không dấu.</summary>
    public static IReadOnlyList<DashboardRowDto> Rows(IEnumerable<(StudentSnapshot Student, StudentTasks Tasks)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows
            .OrderBy(r => r.Tasks.Tasks.Count == 0 ? int.MaxValue : (int)r.Tasks.Tasks[0].Kind)
            .ThenBy(r => r.Student.SearchKey, StringComparer.Ordinal)
            .Select(r => Row(r.Student, r.Tasks))
            .ToList();
    }

    private static DashboardRowDto Row(StudentSnapshot student, StudentTasks tasks) =>
        new(student.Id, student.FullName, student.Email, StatusOf(student), student.CoachingStatus.ToString(), student.AccountStatus.ToString(),
            tasks.CurrentPhase is { } phase
                ? new DashboardPhaseDto(phase.Id, phase.Name, phase.Status.ToString(), phase.StartDate, phase.EndDate,
                    tasks.Position.Kind is PositionKind.Week or PositionKind.LastWeek ? tasks.Position.Week : null, phase.Weeks)
                : null,
            Position(tasks.Position),
            tasks.Tasks.Select(Task).ToList(),
            Activity(tasks.LastActivity));

    private static PhasePositionDto Position(PhasePosition p) =>
        new(p.Kind switch
            {
                PositionKind.Week => "week",
                PositionKind.LastWeek => "lastWeek",
                PositionKind.StartsOn => "startsOn",
                PositionKind.Overdue => "overdue",
                PositionKind.Paused => "paused",
                _ => "none",
            },
            p.Week, p.Weeks, p.From, p.To, p.Date, p.Days);

    private static CoachTaskDto Task(CoachTask t) =>
        new(t.Kind switch
            {
                CoachTaskKind.Review => "review",
                CoachTaskKind.Overdue => "overdue",
                CoachTaskKind.MissingCheckIn => "missingCheckIn",
                CoachTaskKind.MissingLog => "missingLog",
                CoachTaskKind.Ending => "ending",
                CoachTaskKind.NoNext => "noNext",
                CoachTaskKind.NoPhase => "noPhase",
                _ => "pending",
            },
            t.Weeks, t.Days, t.Sessions,
            t.NextPhase is { } next ? new NextPhaseDto(next.Name, next.Status.ToString()) : null,
            t.Review is { } r ? new ReviewRefDto(r.PhaseId, r.Week) : null);

    private static LastActivityDto? Activity(StudentAction? action) =>
        action is null
            ? null
            : new LastActivityDto(action.Kind switch
                {
                    StudentActionKind.ReviewSubmitted => "review",
                    StudentActionKind.CheckIn => "checkIn",
                    StudentActionKind.SessionLogged => "log",
                    _ => "credentialsSent",
                },
                action.Week, action.Session, action.At);
}
