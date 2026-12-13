using Coaching.Application.Common;
using Coaching.Application.Tracking.Queries;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// Bộ lọc dashboard: từ khoá đã chuẩn hoá, trạng thái (all | active | pending | paused | ended), phase hiện tại (all | running | scheduled | draft),
/// nhóm việc (all | review | overdue | missing | ending | noNext | pending). Trống = "all".
/// </summary>
public sealed record DashboardFilter(string Keyword, string Status, PhaseStatus? Phase, CoachTaskGroup? Group)
{
    private static readonly string[] Statuses = ["all", "active", "pending", "paused", "ended"];

    private static readonly Dictionary<string, PhaseStatus?> PhaseFilters = new()
    {
        ["all"] = null,
        ["running"] = PhaseStatus.Running,
        ["scheduled"] = PhaseStatus.Scheduled,
        ["draft"] = PhaseStatus.Draft,
    };

    public static Result<DashboardFilter> Parse(DashboardQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var status = OrAll(query.Status);
        var group = OrAll(query.Group);
        if (!Statuses.Contains(status) || !PhaseFilters.TryGetValue(OrAll(query.Phase), out var phase) || !DashboardViews.GroupKeys.Contains(group))
            return TrackingErrors.FilterInvalid;
        CoachTaskGroup? groupValue = group == "all" ? null : Enum.GetValues<CoachTaskGroup>().Single(g => DashboardViews.GroupKey(g) == group);
        // @BR-f08-dashboard-tien-do-011: chuẩn hoá giống Student.SearchKey (bỏ dấu, đ → d, chữ thường)
        return new DashboardFilter(SearchText.Normalize(query.Q), status, phase, groupValue);
    }

    public bool Matches(StudentSnapshot student, StudentTasks tasks)
    {
        ArgumentNullException.ThrowIfNull(student);
        ArgumentNullException.ThrowIfNull(tasks);
        // @BR-f08-dashboard-tien-do-011: khớp một phần tên hoặc email
        if (Keyword.Length > 0 && !student.SearchKey.Contains(Keyword, StringComparison.Ordinal))
            return false;
        // @BR-f08-dashboard-tien-do-012: "Tất cả" không gồm học viên Đã kết thúc
        var status = DashboardViews.StatusOf(student);
        if (Status == "all" ? status == "ended" : status != Status)
            return false;
        // @BR-f08-dashboard-tien-do-013: phase hiện tại = đang chạy, nếu không có thì Nháp / Đã lên lịch sớm nhất
        // "Đang chạy" gồm cả phase Tạm dừng (live) — học viên có phase tạm dừng không biến mất khỏi bộ lọc
        return Phase is null || (tasks.CurrentPhase?.Status is { } current && (current == Phase || (Phase == PhaseStatus.Running && current.IsLive())));
    }

    /// <summary>@BR-f08-dashboard-tien-do-014: chọn nhóm chỉ lọc danh sách, không đổi số đếm.</summary>
    public bool InGroup(StudentTasks tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        return Group is null || tasks.Tasks.Any(t => t.Group == Group);
    }

    private static string OrAll(string? value) => string.IsNullOrWhiteSpace(value) ? "all" : value.Trim();
}
