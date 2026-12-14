using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Client;

[Collection(ApiCollection.Name)]
public sealed class MyWeekApiTests(ApiFactory factory)
{
    // @ADR-f11-hom-nay-lich-dinh-duong-005: tuần 1 (bắt đầu hôm nay, 1 tuần) — 7 ngày, buổi hôm nay dời được sang 6 ngày còn lại
    [Fact]
    public async Task ADR005_Week_lists_days_with_move_targets()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var response = await client.GetAsync(ClientRequests.WeekUrl(phase.Id, 1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var week = (await response.Content.ReadFromJsonAsync<MyWeekDto>(JsonSerializerOptions.Web))!;
        Assert.Equal(7, week.Days.Count);
        var session = Assert.Single(week.Days[0].Sessions);
        Assert.Equal(("Full body", true, 6), (session.Name, session.CanMove, session.MoveTargets.Count));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: lịch phase của học viên khác → 404 phase.not_found; coach gọi → 403
    [Fact]
    public async Task NFR001_Week_of_another_student_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ownerId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, ownerId);
        var (other, _) = await ClientRequests.StudentAsync(factory);

        await PhaseRequests.AssertProblemAsync(await other.GetAsync(ClientRequests.WeekUrl(phase.Id, 1)), HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(ClientRequests.WeekUrl(phase.Id, 1))).StatusCode);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-003 tech-design §3: phase Nháp → 404; tuần ngoài số tuần → 400 plan.week_invalid
    [Fact]
    public async Task ADR005_Draft_phase_and_week_out_of_range_are_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var running = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase nháp", PhaseLifecycleRequests.Today(factory).AddDays(60)));

        await PhaseRequests.AssertProblemAsync(await client.GetAsync(ClientRequests.WeekUrl(draft.Id, 1)), HttpStatusCode.NotFound, "phase.not_found");
        // @BR-f14-chinh-hanh-vi-nho-004: phase 1 tuần bắt đầu hôm nay — buổi kế tiếp (≤ hôm nay + 7) có thể mở tuần 2; tuần 3 luôn ngoài tuần xem được
        await PhaseRequests.AssertProblemAsync(await client.GetAsync(ClientRequests.WeekUrl(running.Id, 3)), HttpStatusCode.BadRequest, "plan.week_invalid");
    }

    // @BR-f14-chinh-hanh-vi-nho-006 @BR-f14-chinh-hanh-vi-nho-004: phase 4 tuần bắt đầu 28 ngày trước (đồng hồ thật — như 30/11 → hôm nay 28/12): tuần 5
    // quá hạn có Pull ngày mai (sau hôm nay), không dời được, không lỗi 500; weekStarts có 5 tuần; tuần 7 ngoài tuần xem được
    [Fact]
    public async Task BR006_Overdue_week_has_template_sessions_after_today()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var today = PhaseLifecycleRequests.Today(factory);
        var phase = await SessionMoveRequests.RunningAsync(factory, admin, studentId, today.AddDays(-28));

        var response = await client.GetAsync(ClientRequests.WeekUrl(phase.Id, 5));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var week = (await response.Content.ReadFromJsonAsync<MyWeekDto>(JsonSerializerOptions.Web))!;
        var pull = week.Days.Single(d => d.Date == today.AddDays(1)).Sessions.Single();
        Assert.Equal("Pull", pull.Name);
        Assert.False(pull.CanMove);
        Assert.Empty(pull.MoveTargets);
        Assert.Equal(5, week.Phase.WeekStarts.Count);
        Assert.Equal(today, week.Phase.WeekStarts[4]);
        Assert.Equal(4, week.Phase.Weeks);
        await PhaseRequests.AssertProblemAsync(await client.GetAsync(ClientRequests.WeekUrl(phase.Id, 7)), HttpStatusCode.BadRequest, "plan.week_invalid");
    }

    // @BR-f14-chinh-hanh-vi-nho-010 @ADR-f14-chinh-hanh-vi-nho-005: ngày nghỉ (ngày thứ 7 của tuần 1) theo bản 1 (8.000–10.000 bước, 3 lít) dù hôm nay đã theo bản 2 (từ 10.000 bước)
    [Fact]
    public async Task BR010_Rest_day_carries_the_targets_of_its_own_version()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var today = PhaseLifecycleRequests.Today(factory);
        var start = today.AddDays(-16);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, start, 3);
        draft = await PhaseRequests.SaveOkAsync(admin, draft, c => c with
        {
            Targets = new TargetsCommand(new TargetCommand("Range", 8000, 10000), null, new TargetCommand("Exact", 3, null), null, null),
        });
        var phase = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
        var v2 = await PhaseVersionRequests.CreateAsync(admin, phase, today, "tăng bước", PhaseRequests.SaveCommand(phase) with
        {
            Targets = new TargetsCommand(new TargetCommand("AtLeast", 10000, null), null, new TargetCommand("Exact", 3, null), null, null),
        });
        Assert.Equal(HttpStatusCode.Created, v2.StatusCode);

        var week = (await client.GetFromJsonAsync<MyWeekDto>(ClientRequests.WeekUrl(phase.Id, 1), JsonSerializerOptions.Web))!;

        var restDay = week.Days.Single(d => d.Date == start.AddDays(6));
        Assert.Equal(new MyTargetDto("Range", 8000m, 10000m), restDay.Targets!.Steps);
        Assert.Equal(3m, restDay.Targets.Water!.From);
        var thisWeek = (await client.GetFromJsonAsync<MyWeekDto>(ClientRequests.WeekUrl(phase.Id, 3), JsonSerializerOptions.Web))!;
        Assert.Equal("AtLeast", thisWeek.Days.Single(d => d.Date == today).Targets!.Steps!.Kind);
    }
}
