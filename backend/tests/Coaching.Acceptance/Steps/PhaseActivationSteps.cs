using Coaching.Acceptance.Support;
using Coaching.Infrastructure.Plans;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a Task 3 — tự chuyển Đã lên lịch → Đang chạy (BR-f06a-phat-hanh-vong-doi-015…018, NFR-f06a-phat-hanh-vong-doi-001). Given trạng
/// phase, "thời điểm hiện tại là …" (tua đồng hồ + coach mở danh sách phase) và Then trạng thái phase là step dùng chung của Task 1.
/// Worker nền tắt trong acceptance (PhaseActivation:Enabled=false — AcceptanceContext).
/// </summary>
[Binding]
public sealed class PhaseActivationSteps(StudentApi students, PhaseApi phases, AcceptanceContext ctx)
{
    // @BR-f06a-phat-hanh-vong-doi-015 NFR-f06a-phat-hanh-vong-doi-001: "không hoạt động" = không request nào, không worker (đã tắt) trong
    // khoảng đó. Lúc bắt đầu ngừng hệ thống còn chạy: coach mở phase thấy vẫn chờ (chưa tới 00:00 ngày hẹn). Step When sau đó tua tới
    // lúc hoạt động lại và đọc.
    [Given(@"^hệ thống không hoạt động từ ""(\d\d/\d\d/\d{4}) (\d\d):(\d\d)"" đến ""(\d\d/\d\d/\d{4}) (\d\d):(\d\d)"" theo giờ Việt Nam$")]
    public async Task SystemDown(string fromDate, int fromHour, int fromMinute, string toDate, int toHour, int toMinute)
    {
        var from = StepText.VietnamTime(fromDate, fromHour, fromMinute);
        Assert.True(from < StepText.VietnamTime(toDate, toHour, toMinute), "Khoảng ngừng phải kết thúc sau khi bắt đầu.");

        await students.MoveClockToAsync(from);
        Assert.Equal("Scheduled", (await phases.GetAsync(phases.Phase)).Status);
    }

    // When `coach đổi ngày bắt đầu của phase "…" thành "…"` (BR-015 + BR-032) do Task 5 sở hữu (PhaseEditLifecycleSteps.ChangeStart) — Task 3 KHÔNG
    // bind (trùng câu → ambiguous). Scenario BR-015 "Đổi ngày bắt đầu … về hôm nay" thiếu step từ Task 3 tới Task 5 (chấp nhận).

    // NFR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-005: hai vòng quét liên tiếp của worker (bản trong DI của host)
    [When(@"^cơ chế tự chuyển trạng thái chạy hai lần liên tiếp$")]
    public async Task RunTwice()
    {
        var worker = ctx.Host.Services.GetRequiredService<PhaseActivationWorker>();
        await worker.RunOnceAsync();
        await worker.RunOnceAsync();
    }
}
