using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSummaryApiTests(ApiFactory factory)
{
    // @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028 @ADR-f10-chuyen-phase-006: phase Tạm dừng chưa có check-in — dòng chỉ tiêu theo chỉ số phase theo dõi
    // (mặc định cân nặng, bước, ngủ, tuân thủ) + buổi hoàn thành; cân nặng "Chưa có số liệu"; phase kế tiếp; lịch sử có dòng tạm dừng; tuần hiện tại
    [Fact]
    public async Task BR027_Summary_of_a_paused_phase()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var next = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, running.EndDate.AddDays(1), 4, "Phase 3");
        await PhaseRequests.SetStatusAsync(factory, next.Id, "Scheduled");
        await PhaseChangeRequests.PauseOkAsync(admin, running);

        var summary = (await admin.GetFromJsonAsync<PhaseSummaryDto>(PhaseChangeRequests.Url(running.Id, "summary")))!;

        Assert.Equal(("Paused", (DateOnly?)today, today, running.EndDate, (int?)2),
            (summary.Status, summary.PausedSince, summary.Today, summary.EndDate, summary.WeekOf));
        Assert.Equal(new[] { "weight", "steps", "sessions", "sleep", "trainingAdherence", "dietAdherence" }, summary.Results.Select(r => r.Metric));
        Assert.Equal("NoData", summary.Results.Single(r => r.Metric == "weight").Verdict);
        Assert.Equal(("Phase 3", "Scheduled", running.EndDate.AddDays(1)), (summary.NextPhase!.Name, summary.NextPhase.Status, summary.NextPhase.StartDate));
        Assert.Contains(summary.History, h => h.Action == "phase.paused");
        Assert.Null(summary.Conclusion);
    }

    // @BR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-006: phase Đã kết thúc — kết luận (người sửa, thời điểm) và lý do / mục tiêu phase tiếp theo cho coach
    [Fact]
    public async Task BR005_Summary_of_an_ended_phase_shows_the_conclusion_to_the_coach()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-10));
        var ended = await admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "end"),
            new { version = running.Version, conclusion = "Đạt mục tiêu", nextPhaseNote = "Chuyển sang Lean bulk" });
        Assert.True(ended.StatusCode == HttpStatusCode.OK, await ended.Content.ReadAsStringAsync());

        var summary = (await admin.GetFromJsonAsync<PhaseSummaryDto>(PhaseChangeRequests.Url(running.Id, "summary")))!;

        Assert.Equal(("Ended", (int?)null, "Đạt mục tiêu", "Chuyển sang Lean bulk"),
            (summary.Status, summary.WeekOf, summary.Conclusion!.Conclusion, summary.NextPhaseNote));
        Assert.False(string.IsNullOrEmpty(summary.Conclusion.UpdatedBy));
        Assert.NotNull(summary.Conclusion.UpdatedAt);
    }

    // NFR-f10-chuyen-phase-001: coach khác → 404; học viên → 403
    [Fact]
    public async Task NFR001_Summary_is_only_for_the_students_coach()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-10));
        var url = PhaseChangeRequests.Url(running.Id, "summary");

        Assert.Equal(HttpStatusCode.NotFound, (await (await PhaseChangeRequests.OtherCoachClientAsync(factory)).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await PhaseChangeRequests.StudentClientAsync(factory)).GetAsync(url)).StatusCode);
    }
}
