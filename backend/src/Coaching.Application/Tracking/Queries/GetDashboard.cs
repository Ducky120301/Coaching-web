using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>GET /api/admin/dashboard?q=&amp;status=&amp;phase=&amp;group=.</summary>
public sealed record DashboardQuery(string? Q, string? Status, string? Phase, string? Group);

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: nạp snapshot mọi học viên của coach (số truy vấn cố định) rồi xếp việc bằng hàm thuần CoachTaskRules trong bộ nhớ.
/// NFR-f08-dashboard-tien-do-002: chỉ coach đang đăng nhập (AdminOnly ở controller).
/// </summary>
public sealed class GetDashboardHandler(CurrentCoach currentCoach, IDashboardSnapshotReader reader, IClock clock)
{
    public async Task<Result<DashboardDto>> HandleAsync(DashboardQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var filter = DashboardFilter.Parse(query);
        if (!filter.IsSuccess)
            return filter.Error!;
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f08-dashboard-tien-do-003: "hôm nay" = ngày giờ Việt Nam của đồng hồ hệ thống
        var today = clock.Today;
        var students = await reader.ReadAsync(coach.Id, today, ct);
        var matched = students
            .Select(s => (Student: s, Tasks: CoachTaskRules.Evaluate(s, today)))
            .Where(e => filter.Value.Matches(e.Student, e.Tasks))
            .ToList();
        // @BR-f08-dashboard-tien-do-014 @BR-f08-dashboard-tien-do-015: đếm sau tìm / lọc; nhóm đang chọn chỉ lọc danh sách
        return new DashboardDto(today,
            DashboardViews.Groups(matched.Select(e => e.Tasks).ToList()),
            DashboardViews.Rows(matched.Where(e => filter.Value.InGroup(e.Tasks))));
    }
}
