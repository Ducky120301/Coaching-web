using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseResumeApiTests(ApiFactory factory)
{
    // @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-021: dừng từ 5 ngày trước → xem trước: dừng 5 ngày, kết thúc lùi 5 ngày, buổi
    // còn lại từ hôm nay; tiếp tục → Đang chạy, tuần có ngày dừng vẫn đủ 7 ngày tập; lịch sử phase.resumed
    [Fact]
    public async Task BR020_Resume_after_5_days_moves_the_end_and_keeps_7_training_days_a_week()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        await PhaseChangeRequests.PausedSinceAsync(factory, running.Id, today.AddDays(-5));
        var paused = await PhaseRequests.GetAsync(admin, running.Id);

        var preview = (await admin.GetFromJsonAsync<ResumePreviewDto>(PhaseChangeRequests.Url(running.Id, "resume-preview")))!;

        Assert.Equal((today, 5, running.EndDate.AddDays(5)), (preview.ResumeOn, preview.PausedDays, preview.NewEndDate));
        Assert.NotEmpty(preview.RemainingSessions);
        Assert.All(preview.RemainingSessions, s => Assert.True(s.Date >= today));
        Assert.Empty(preview.Shifts);

        var response = await PhaseChangeRequests.ResumeAsync(admin, paused);

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var resumed = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(("Running", running.EndDate.AddDays(5), (DateOnly?)null), (resumed.Status, resumed.EndDate, resumed.PausedSince));
        var week = Assert.Single(resumed.WeekRanges, w => w.PausedDays > 0);
        Assert.Equal(7, week.End.DayNumber - week.Start.DayNumber + 1 - week.PausedDays);
        Assert.Equal((today.AddDays(-5), (DateOnly?)today), (resumed.Pauses!.Single().PausedOn, resumed.Pauses!.Single().ResumedOn));
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, running.Id), r => r.Action == "phase.resumed");
        Assert.Equal(((int?)5, (DateOnly?)running.EndDate, (DateOnly?)running.EndDate.AddDays(5), "Tiếp tục phase"),
            (row.PausedDays, row.PreviousEnd, row.NewEnd, row.Label));
    }

    // @BR-f10-chuyen-phase-019: tiếp tục khi chưa xác nhận lịch → 400 phase.resume_schedule_unconfirmed; phase vẫn Tạm dừng
    [Fact]
    public async Task BR019_Resume_without_schedule_confirmation_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var paused = await PhaseChangeRequests.PauseOkAsync(admin, running);

        var response = await PhaseChangeRequests.ResumeAsync(admin, paused, scheduleConfirmed: false);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.resume_schedule_unconfirmed");
        Assert.Equal("Paused", (await PhaseRequests.GetAsync(admin, running.Id)).Status);
    }
}
