using System.Globalization;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a (Task 1): lịch sử đổi trạng thái phase qua GET …/history. "Nháp → Đã lên lịch" = (from, to) theo tên PhaseStatus. Dòng
/// "sửa phase đã lên lịch" (BR-f06a-phat-hanh-vong-doi-035) do Task 5 bind ở PhaseEditLifecycleSteps.
/// </summary>
[Binding]
public sealed class PhaseHistorySteps(PhaseLifecycleApi lifecycle)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["Nháp"] = "Draft",
        ["Đã lên lịch"] = "Scheduled",
        ["Đang chạy"] = "Running",
        ["Kết thúc"] = "Ended",
    };

    private async Task<IReadOnlyList<PhaseHistoryItemDto>> RowsAsync(string phase, string transition)
    {
        var parts = transition.Split(" → ");
        Assert.Equal(2, parts.Length);
        var (from, to) = (Statuses[parts[0]], Statuses[parts[1]]);
        return (await lifecycle.HistoryAsync(phase)).Where(r => r.From == from && r.To == to).ToList();
    }

    /// <summary>"dd/MM/yyyy HH:mm" giờ VN.</summary>
    private static DateTimeOffset At(string dateTime)
    {
        var parts = dateTime.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    private static DateTimeOffset ToMinute(DateTimeOffset instant) =>
        new(instant.Ticks - instant.Ticks % TimeSpan.TicksPerMinute, instant.Offset);

    // @BR-f06a-phat-hanh-vong-doi-034: đúng một dòng của coach, thời điểm (giờ VN, tới phút) và ngày bắt đầu liên quan
    [Then("^lịch sử của phase " + Q + " có đúng một dòng " + Q + " do coach " + Q + " lúc " + Q + ", bắt đầu " + Q + "$")]
    public async Task OneRowByCoachAt(string phase, string transition, string coach, string at, string start)
    {
        var row = Assert.Single(await RowsAsync(phase, transition));
        Assert.Equal((false, coach), (row.BySystem, row.ActorName));
        Assert.Equal(At(at), ToMinute(row.OccurredAt));
        Assert.Equal(StepText.ParseDate(start), row.StartDate);
    }

    // @BR-f06a-phat-hanh-vong-doi-034 (tự chạy — Task 3 làm xanh): người thực hiện là "Hệ thống"
    [Then("^lịch sử của phase " + Q + " có đúng một dòng " + Q + " do Hệ thống$")]
    public async Task OneRowBySystem(string phase, string transition)
    {
        var row = Assert.Single(await RowsAsync(phase, transition));
        Assert.Equal((true, PhaseAudit.SystemActorName), (row.BySystem, row.ActorName));
    }

    // NFR-f06a-phat-hanh-vong-doi-001 (Task 3): đúng một dòng, bất kể ai
    [Then("^lịch sử của phase " + Q + " có đúng một dòng " + Q + "$")]
    public async Task OneRow(string phase, string transition) => Assert.Single(await RowsAsync(phase, transition));

    // @BR-f06a-phat-hanh-vong-doi-034 (kết thúc — Task 4): dòng của coach kèm ngày kết thúc thực tế
    [Then("^lịch sử của phase " + Q + " có dòng " + Q + " do coach " + Q + ", ngày kết thúc " + Q + "$")]
    public async Task RowByCoachEndedOn(string phase, string transition, string coach, string endedOn) =>
        Assert.Contains(await RowsAsync(phase, transition),
            r => !r.BySystem && r.ActorName == coach && r.EndedOn == StepText.ParseDate(endedOn));

    // @BR-f06a-phat-hanh-vong-doi-034 (phase kế tiếp chạy khi kết thúc — Task 4, OQ-T3): dòng của coach kèm ngày bắt đầu
    [Then("^lịch sử của phase " + Q + " có dòng " + Q + " do coach " + Q + ", bắt đầu " + Q + "$")]
    public async Task RowByCoachStarting(string phase, string transition, string coach, string start) =>
        Assert.Contains(await RowsAsync(phase, transition),
            r => !r.BySystem && r.ActorName == coach && r.StartDate == StepText.ParseDate(start));

    // @BR-f06a-phat-hanh-vong-doi-034 (lệnh bị từ chối) @BR-f06a-phat-hanh-vong-doi-035 (lưu nháp — Task 5): không có dòng nào
    [Then("^lịch sử của phase " + Q + " không có dòng nào$")]
    public async Task NoRows(string phase) => Assert.Empty(await lifecycle.HistoryAsync(phase));
}
