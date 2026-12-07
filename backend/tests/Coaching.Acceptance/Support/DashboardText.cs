using System.Globalization;
using Coaching.Application.Tracking;

namespace Coaching.Acceptance.Support;

/// <summary>
/// @ADR-f08-dashboard-tien-do-006: ghép câu từ mã + tham số như frontend (dashboard.models.ts) để so với câu của living doc.
/// </summary>
public static class DashboardText
{
    public static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Tất cả"] = "all",
        ["Review chờ xem"] = "review",
        ["Phase quá hạn"] = "overdue",
        ["Thiếu log, check-in"] = "missing",
        ["Sắp hết phase"] = "ending",
        ["Chưa có phase sau"] = "noNext",
        ["Chờ kích hoạt"] = "pending",
    };

    public const string NoTask = "Không có việc";

    public static string GroupOf(string kind) => kind switch
    {
        "review" => "review",
        "overdue" => "overdue",
        "missingCheckIn" or "missingLog" => "missing",
        "ending" => "ending",
        "noNext" or "noPhase" => "noNext",
        "pending" => "pending",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static IReadOnlyList<string> GroupsOf(DashboardRowDto row) => row.Tasks.Select(t => GroupOf(t.Kind)).Distinct().ToList();

    public static string Task(CoachTaskDto task) => task.Kind switch
    {
        "review" when task.Weeks!.Count == 1 => $"Review tuần {task.Weeks![0]} chờ xem",
        "review" => $"{task.Weeks!.Count} review chờ xem (tuần {string.Join(", ", task.Weeks!)})",
        "overdue" when task.NextPhase is { } next =>
            $"Quá {task.Days} ngày, {Lower(next.Name)} {(next.Status == "Scheduled" ? "đã lên lịch" : "đang nháp")}",
        "overdue" => $"Quá {task.Days} ngày",
        "missingCheckIn" => $"Thiếu check-in {task.Days} ngày",
        "missingLog" => $"Thiếu nhật ký {task.Sessions} buổi",
        "ending" => "Sắp hết phase",
        "noNext" => "Chưa có phase kế tiếp",
        "noPhase" => "Chưa có phase nào",
        "pending" => "Chưa kích hoạt tài khoản",
        _ => throw new ArgumentOutOfRangeException(nameof(task), task.Kind, null),
    };

    /// <summary>Mỗi việc một câu; không có việc → "Không có việc".</summary>
    public static IReadOnlyList<string> Tasks(DashboardRowDto row) => row.Tasks.Count == 0 ? [NoTask] : row.Tasks.Select(Task).ToList();

    public static string Position(PhasePositionDto p) => p.Kind switch
    {
        "week" => $"Tuần {p.Week}/{p.Weeks}, {Range(p.From!.Value, p.To!.Value)}",
        "lastWeek" => $"Tuần {p.Week}/{p.Weeks}, kết thúc {DayMonth(p.Date!.Value)}",
        "startsOn" => $"Bắt đầu {DayMonth(p.Date!.Value)}",
        "overdue" => $"Quá hạn {p.Days} ngày",
        "paused" => $"Tạm dừng từ {DayMonth(p.Date!.Value)}",
        "none" => "Chưa có phase",
        _ => throw new ArgumentOutOfRangeException(nameof(p), p.Kind, null),
    };

    /// <summary>@BR-f08-dashboard-tien-do-016: nhãn hoạt động gần nhất (không kèm giờ — bước Then so giờ riêng).</summary>
    public static string Activity(LastActivityDto a) => a.Kind switch
    {
        "review" => $"Nộp review tuần {a.Week}",
        "checkIn" => "Check-in",
        "log" => $"Ghi {a.Session}",
        "credentialsSent" => "Gửi thông tin đăng nhập",
        _ => throw new ArgumentOutOfRangeException(nameof(a), a.Kind, null),
    };

    public static string DayMonth(DateOnly d) => d.ToString("dd'/'MM", CultureInfo.InvariantCulture);

    /// <summary>"17–23/11"; khác tháng "28/11–04/12".</summary>
    public static string Range(DateOnly from, DateOnly to) =>
        from.Month == to.Month ? $"{from:dd}–{DayMonth(to)}" : $"{DayMonth(from)}–{DayMonth(to)}";

    private static string Lower(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
