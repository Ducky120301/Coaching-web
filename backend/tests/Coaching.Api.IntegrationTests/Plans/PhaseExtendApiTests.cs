using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseExtendApiTests(ApiFactory factory)
{
    // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-029: phase 2 kết thúc E, phase 3 Đã lên lịch E+1 → xem trước gia hạn 1 tuần:
    // kết thúc E+7, đề xuất phase 3 → E+8; gửi không xác nhận → 409; gửi kèm đề xuất → 5 tuần, phase 3 lùi, lịch sử "Gia hạn phase"
    [Fact]
    public async Task BR012_Extend_with_a_confirmed_shift()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-14));
        var end = running.EndDate;
        var phase3 = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, end.AddDays(1), 4, "Phase 3");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var preview = (await admin.GetFromJsonAsync<ShiftPreviewDto>($"{PhaseChangeRequests.Url(running.Id, "extend-preview")}?weeks=1"))!;
        var unconfirmed = await admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "extend"),
            new { version = running.Version, weeks = 1, shifts = Array.Empty<object>() });
        var confirmed = await admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "extend"),
            new { version = running.Version, weeks = 1, reason = "Chấn thương nhẹ", shifts = preview.Shifts.Select(s => new { phaseId = s.PhaseId, newStart = s.NewStart }) });

        Assert.Equal(end.AddDays(7), preview.NewEndDate);
        Assert.Equal(new[] { (phase3.Id, end.AddDays(8)) }, preview.Shifts.Select(s => (s.PhaseId, s.NewStart)));
        await PhaseRequests.AssertProblemAsync(unconfirmed, HttpStatusCode.Conflict, "phase.shift_confirmation_required");
        Assert.True(confirmed.StatusCode == HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var extended = (await confirmed.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal((5, end.AddDays(7)), (extended.Weeks, extended.EndDate));
        Assert.Equal(end.AddDays(8), (await PhaseRequests.GetAsync(admin, phase3.Id)).StartDate);
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, running.Id), r => r.Action == "phase.extended");
        Assert.Equal(((int?)1, (DateOnly?)end, (DateOnly?)end.AddDays(7), "Chấn thương nhẹ", "Gia hạn phase"),
            (row.WeeksAdded, row.PreviousEnd, row.NewEnd, row.Reason, row.Label));
    }

    // @BR-f10-chuyen-phase-009: ?weeks=0 → 400 phase.extend_weeks_invalid
    [Fact]
    public async Task BR009_Preview_rejects_zero_weeks()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-7));

        var response = await admin.GetAsync($"{PhaseChangeRequests.Url(running.Id, "extend-preview")}?weeks=0");

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.extend_weeks_invalid");
    }

    // NFR-f10-chuyen-phase-002: gia hạn (không xác nhận lùi) đồng thời với phát hành phase nháp bắt đầu sau ngày kết thúc cũ → đúng một thao tác thành công;
    // hai phase không chồng ngày
    [Fact]
    public async Task NFR002_Extend_and_publish_at_the_same_time_never_both_succeed()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-14));
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, running.EndDate.AddDays(3), 4, "Phase 3");

        var responses = await Task.WhenAll(
            admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "extend"), new { version = running.Version, weeks = 1, shifts = Array.Empty<object>() }),
            PhaseLifecycleRequests.PublishAsync(admin, draft));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var phase2 = await PhaseRequests.GetAsync(admin, running.Id);
        var phase3 = await PhaseRequests.GetAsync(admin, draft.Id);
        if (phase3.Status != "Draft")
            Assert.True(phase2.EndDate < phase3.StartDate);
    }
}
