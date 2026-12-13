using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseShiftApiTests(ApiFactory factory)
{
    /// <summary>Phase 2 Đang chạy từ 10 ngày trước (4 tuần, kết thúc E), phase 3 Đã lên lịch E+1, phase 4 Đã lên lịch E+29; phase 2 Tạm dừng từ 5 ngày trước.</summary>
    private async Task<(HttpClient Admin, Guid StudentId, PhaseDetailDto Paused, Guid Phase3, Guid Phase4, DateOnly End)> ArrangeAsync()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var end = running.EndDate;
        var phase3 = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, end.AddDays(1), 4, "Phase 3");
        var phase4 = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, end.AddDays(29), 4, "Phase 4");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, phase4.Id, "Scheduled");
        await PhaseChangeRequests.PausedSinceAsync(factory, running.Id, today.AddDays(-5));
        return (admin, studentId, await PhaseRequests.GetAsync(admin, running.Id), phase3.Id, phase4.Id, end);
    }

    // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-024 @BR-f10-chuyen-phase-030 @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-002: dừng 5 ngày → chưa xác
    // nhận: 409 kèm đề xuất (phase 3 E+6, phase 4 dây chuyền E+34), không đổi gì; xem trước trả cùng đề xuất; xác nhận → cả hai phase lùi cùng lần lưu,
    // mỗi phase một dòng "Lùi ngày bắt đầu"
    [Fact]
    public async Task BR024_Resume_shifts_chained_scheduled_phases_only_after_confirmation()
    {
        var (admin, studentId, paused, phase3, phase4, end) = await ArrangeAsync();

        var unconfirmed = await PhaseChangeRequests.ResumeAsync(admin, paused);

        await PhaseRequests.AssertProblemAsync(unconfirmed, HttpStatusCode.Conflict, "phase.shift_confirmation_required");
        var proposal = await PhaseChangeRequests.ShiftsAsync(unconfirmed);
        Assert.Equal(new[] { (phase3, end.AddDays(6)), (phase4, end.AddDays(34)) }, proposal.Select(s => (s.PhaseId, s.NewStart)));
        Assert.Equal("Paused", (await PhaseRequests.GetAsync(admin, paused.Id)).Status);
        var preview = (await admin.GetFromJsonAsync<ResumePreviewDto>(PhaseChangeRequests.Url(paused.Id, "resume-preview")))!;
        Assert.Equal(proposal.Select(s => (s.PhaseId, s.NewStart)), preview.Shifts.Select(s => (s.PhaseId, s.NewStart)));

        var confirmed = await PhaseChangeRequests.ResumeAsync(admin, paused,
            shifts: preview.Shifts.Select(s => (object)new { phaseId = s.PhaseId, newStart = s.NewStart }).ToArray());

        Assert.True(confirmed.StatusCode == HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var list = await PhaseRequests.ListAsync(admin, studentId);
        Assert.Equal((end.AddDays(6), end.AddDays(34)), (list.Single(p => p.Id == phase3).StartDate, list.Single(p => p.Id == phase4).StartDate));
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, phase3), r => r.Action == "phase.shifted");
        Assert.Equal(((DateOnly?)end.AddDays(1), (DateOnly?)end.AddDays(6), "Lùi ngày bắt đầu"), (row.PreviousStart, row.NewStart, row.Label));
    }

    // NFR-f10-chuyen-phase-003: xác nhận một đề xuất khác đề xuất tính lại → 409 phase.shift_stale; phase 2 vẫn Tạm dừng, phase 3 giữ ngày
    [Fact]
    public async Task NFR003_Stale_proposal_is_rejected()
    {
        var (admin, studentId, paused, phase3, _, end) = await ArrangeAsync();

        var response = await PhaseChangeRequests.ResumeAsync(admin, paused,
            shifts: [new { phaseId = phase3, newStart = end.AddDays(20) }]);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.shift_stale");
        Assert.Equal("Paused", (await PhaseRequests.GetAsync(admin, paused.Id)).Status);
        Assert.Equal(end.AddDays(1), (await PhaseRequests.ListAsync(admin, studentId)).Single(p => p.Id == phase3).StartDate);
    }

    // NFR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-018: hai lần tiếp tục song song (cùng version) → đúng một 200, lần kia 409; khoảng dừng đóng một
    // lần, một dòng phase.resumed
    [Fact]
    public async Task NFR002_Parallel_resumes_succeed_once()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var paused = await PhaseChangeRequests.PauseOkAsync(admin, running);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => PhaseChangeRequests.ResumeAsync(admin, paused)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var phase = await PhaseRequests.GetAsync(admin, running.Id);
        Assert.Equal(("Running", running.EndDate), (phase.Status, phase.EndDate));
        Assert.Single(phase.Pauses!);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityId] = {running.Id.ToString()} AND [Action] = 'phase.resumed'"));
    }
}
