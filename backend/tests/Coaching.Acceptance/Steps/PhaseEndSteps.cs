using System.Net;
using System.Net.Http.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a Task 4 — kết thúc phase và phase kế tiếp (BR-f06a-phat-hanh-vong-doi-019…027). Given trạng thái phase, "hôm nay là …",
/// "thời điểm hiện tại là …", "phase … đang chạy / vẫn đang chạy / vẫn đã lên lịch (bắt đầu …) / vẫn là nháp", "coach đã kết thúc phase …"
/// và bước phát hành là step dùng chung của Task 1. Then đọc chi tiết phase (GET — Status, EndedOn, StartDate, WeekRanges), lịch sử
/// (GET …/history — Reason) hoặc kết quả lệnh kết thúc (ctx.LastResponse — EndPhaseResultDto).
/// </summary>
[Binding]
public sealed class PhaseEndSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi end)
{
    private const string Q = @"""([^""]*)""";
    private const string Date = @"""(\d\d/\d\d/\d{4})""";

    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["Nháp"] = "Draft",
        ["Đã lên lịch"] = "Scheduled",
        ["Đang chạy"] = "Running",
        ["Kết thúc"] = "Ended",
    };

    /// <summary>Dòng lịch sử duy nhất của phase có (from, to) theo câu "Đang chạy → Kết thúc".</summary>
    private async Task<PhaseHistoryItemDto> HistoryRowAsync(string phaseName, string transition)
    {
        var parts = transition.Split(" → ");
        Assert.Equal(2, parts.Length);
        var (from, to) = (Statuses[parts[0]], Statuses[parts[1]]);
        return Assert.Single(await end.HistoryAsync(phaseName), r => r.From == from && r.To == to);
    }

    /// <summary>200 của lệnh kết thúc vừa gửi (When) — EndPhaseResultDto.</summary>
    private async Task<EndPhaseResultDto> EndResultAsync()
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        return (await ctx.LastResponse.Content.ReadFromJsonAsync<EndPhaseResultDto>())!;
    }

    // Given `học viên "…" có phase "…" ở dạng nháp` là step của Task 1 (PhaseLifecycleSteps.HasDraftPhase) — KHÔNG bind lại (ambiguous).

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-024: coach không chọn ngày cho phase kế tiếp (nextStart null = hôm nay)
    [When(@"^coach kết thúc phase " + Q + "$")]
    public Task End(string phaseName) => end.TryEndAsync(phaseName, null);

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — không gửi lý do (reason null)
    [When(@"^coach kết thúc phase " + Q + " mà không ghi lý do$")]
    public Task EndWithoutReason(string phaseName) => end.TryEndAsync(phaseName, null);

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): gửi kèm lý do
    [When(@"^coach kết thúc phase " + Q + " với lý do " + Q + "$")]
    public Task EndWithReason(string phaseName, string reason) => end.TryEndAsync(phaseName, null, reason);

    // @BR-f06a-phat-hanh-vong-doi-025 @BR-f06a-phat-hanh-vong-doi-026
    [When(@"^coach kết thúc phase " + Q
        + " và (không chọn ngày cho phase kế tiếp|giữ ngày đã hẹn cho phase kế tiếp|chọn bắt đầu phase kế tiếp hôm nay)$")]
    public Task EndWithChoice(string phaseName, string choice) => end.TryEndAsync(phaseName, choice switch
    {
        "giữ ngày đã hẹn cho phase kế tiếp" => EndPhaseHandler.NextStartScheduled,
        "chọn bắt đầu phase kế tiếp hôm nay" => EndPhaseHandler.NextStartToday,
        _ => null,
    });

    // @BR-f06a-phat-hanh-vong-doi-025: một ngày cụ thể (không phải "today"/"scheduled") — gửi dạng yyyy-MM-dd như web sẽ gửi nếu cho nhập ngày
    [When(@"^coach kết thúc phase " + Q + " và chọn ngày " + Date + " cho phase kế tiếp$")]
    public Task EndWithDate(string phaseName, string date) =>
        end.TryEndAsync(phaseName, StepText.ParseDate(date).ToString("yyyy-MM-dd"));

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-027
    [Then(@"^phase " + Q + " đã kết thúc$")]
    public async Task IsEnded(string phaseName)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal("Ended", phase.Status);
        Assert.NotNull(phase.EndedOn);
    }

    // Then `phase "…" vẫn đã kết thúc` là step của Task 1 (PhaseLifecycleSteps.StillEnded) — KHÔNG bind lại (ambiguous).

    // @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế = ngày coach kết thúc (giờ VN)
    [Then(@"^phase " + Q + " đã kết thúc, ngày kết thúc " + Date + "$")]
    public async Task EndedOn(string phaseName, string date)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(("Ended", (DateOnly?)StepText.ParseDate(date)), (phase.Status, phase.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-026
    [Then(@"^phase " + Q + " đang chạy, bắt đầu " + Date + "$")]
    public async Task RunningFrom(string phaseName, string date)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(("Running", StepText.ParseDate(date)), (phase.Status, phase.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: tuần 1 = 7 ngày từ ngày bắt đầu thật của phase kế tiếp
    [Then(@"^phase " + Q + " đang chạy, tuần 1 từ " + Date + " đến " + Date + "$")]
    public async Task RunningFirstWeek(string phaseName, string from, string to)
    {
        var phase = await phases.GetAsync(phaseName);
        var week1 = phase.WeekRanges.Single(w => w.Number == 1);
        Assert.Equal(("Running", StepText.ParseDate(from), StepText.ParseDate(to)), (phase.Status, week1.Start, week1.End));
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-022
    [Then(@"^việc kết thúc bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.end_not_running");

    // @BR-f06a-phat-hanh-vong-doi-025
    [Then(@"^việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ$")]
    public Task RejectedNextStart() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.next_start_invalid");

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): dòng "Đang chạy → Kết thúc" không có lý do
    [Then(@"^dòng lịch sử " + Q + " của phase " + Q + " không có lý do$")]
    public async Task HistoryWithoutReason(string transition, string phaseName) =>
        Assert.Null((await HistoryRowAsync(phaseName, transition)).Reason);

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do coach ghi được lưu cùng dòng kết thúc
    [Then(@"^dòng lịch sử " + Q + " của phase " + Q + " có lý do " + Q + "$")]
    public async Task HistoryWithReason(string transition, string phaseName, string reason) =>
        Assert.Equal(reason, (await HistoryRowAsync(phaseName, transition)).Reason);

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): bắt đầu hôm nay sẽ chồng phase hẹn sau nữa → phase kế tiếp chạy theo ngày đã hẹn, kết quả
    // báo keptScheduledStart + tên phase bị chồng
    [Then(@"^coach được báo đã giữ ngày hẹn " + Date + " vì chồng phase " + Q + "$")]
    public async Task KeptScheduledDate(string date, string other)
    {
        var next = (await EndResultAsync()).Next;
        Assert.NotNull(next);
        Assert.Equal((true, StepText.ParseDate(date), other), (next.KeptScheduledStart, next.StartDate, next.OverlapsPhaseName));
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): không chồng → không có thông báo giữ ngày hẹn
    [Then(@"^coach không nhận thông báo giữ ngày hẹn$")]
    public async Task NoKeptNotice()
    {
        var next = (await EndResultAsync()).Next;
        Assert.False(next?.KeptScheduledStart ?? false);
        Assert.Null(next?.OverlapsPhaseName);
    }
}
