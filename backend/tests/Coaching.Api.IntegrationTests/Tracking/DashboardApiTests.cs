using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Domain.Plans;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class DashboardApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    // @ADR-f08-dashboard-tien-do-006: việc trả dạng mã + tham số (không câu), theo thứ tự @BR-f08-dashboard-tien-do-010;
    // @ADR-f08-dashboard-tien-do-004: dashboard của coach mới chỉ có học viên của coach đó; nhóm đếm đủ 7 khoá
    [Fact]
    public async Task ADR006_Rows_carry_task_codes_with_parameters_in_priority_order()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var phase = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 1, 7)));
        // không theo dõi chỉ số nào, không có buổi → Task 3 (thiếu log/check-in) không thêm việc cho test này
        await PhaseRequests.SaveOkAsync(coach, phase, c => c with { CheckInMetrics = [] });
        var next = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 3", new DateOnly(2030, 3, 4)));
        await DashboardRequests.SetPhaseAsync(factory, phase.Id, PhaseStatus.Running, Today.AddDays(-30)); // 4 tuần → kết thúc today − 3
        await DashboardRequests.SetPhaseAsync(factory, next.Id, PhaseStatus.Scheduled, Today.AddDays(7));

        var dashboard = await DashboardRequests.GetAsync(coach);

        Assert.Equal(Today, dashboard.Today);
        var row = Assert.Single(dashboard.Rows);
        Assert.Equal(("Hoàng Minh Đức", "pending", "Active", "PendingActivation"), (row.FullName, row.Status, row.CoachingStatus, row.AccountStatus));
        Assert.Equal(new[] { "overdue", "pending" }, row.Tasks.Select(t => t.Kind));
        Assert.Equal(3, row.Tasks[0].Days);
        Assert.Equal(("Phase 3", "Scheduled"), (row.Tasks[0].NextPhase!.Name, row.Tasks[0].NextPhase!.Status));
        Assert.Equal(("overdue", (int?)3), (row.Position.Kind, row.Position.Days));
        Assert.Equal(("Phase 2", "Running", Today.AddDays(-30), (int?)null), (row.Phase!.Name, row.Phase.Status, row.Phase.StartDate, row.Phase.Week));
        Assert.Null(row.LastActivity);
        Assert.Equal(new[] { ("all", 1), ("review", 0), ("overdue", 1), ("missing", 0), ("ending", 0), ("noNext", 0), ("pending", 1) },
            dashboard.Groups.Select(g => (g.Key, g.Count)));
    }

    // @BR-f08-dashboard-tien-do-017: học viên Tạm dừng → vị trí "paused" kèm ngày bắt đầu tạm dừng (giờ VN)
    [Fact]
    public async Task BR017_Paused_student_shows_the_pause_date()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Ngô Đức Thịnh");
        await PhaseRequests.ChangeCoachingStatusAsync(coach, student.Id, "Paused");

        var row = Assert.Single((await DashboardRequests.GetAsync(coach)).Rows);

        Assert.Equal(("paused", "paused", Today), (row.Status, row.Position.Kind, row.Position.Date!.Value));
    }
}
