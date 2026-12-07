using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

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

    // @ADR-f08-dashboard-tien-do-003 @ADR-f08-dashboard-tien-do-004: phiên bản hiệu lực hôm nay bỏ buổi của thứ hôm qua → dashboard vẫn tính buổi hôm qua
    // theo phiên bản cũ (nạp aggregate cho phase có phiên bản trong cửa sổ), nên thiếu nhật ký 2 buổi chứ không phải 1
    [Fact]
    public async Task ADR003_Missing_logs_follow_the_version_in_effect_on_each_day()
    {
        var (coachId, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Vũ Minh Tâm");
        var draft = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 1, 7), 4, 7));
        await PhaseRequests.SaveOkAsync(coach, draft, c => c with
        {
            Sessions = Enumerable.Range(0, 7).Select(d => new SessionDraft(null, $"Buổi {d}", null, null, null, null, d, [])).ToList(),
            CheckInMetrics = [],
        });
        await DashboardRequests.SetPhaseAsync(factory, draft.Id, PhaseStatus.Running, Today.AddDays(-10));
        var yesterdayWeekday = PhaseSession.WeekdayOf(Today.AddDays(-1));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var phase = (await scope.ServiceProvider.GetRequiredService<IPhaseRepository>().GetAsync(draft.Id, coachId))!;
            var content = phase.CaptureContent();
            phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != yesterdayWeekday).ToList(), SessionsPerWeek = 6 },
                Today, "Bỏ buổi", Today, Guid.NewGuid(), DateTimeOffset.UtcNow);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var row = Assert.Single((await DashboardRequests.GetAsync(coach)).Rows);

        Assert.Equal(2, row.Tasks.Single(t => t.Kind == "missingLog").Sessions);
    }
}
