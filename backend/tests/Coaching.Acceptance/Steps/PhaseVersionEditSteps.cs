using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 4 sở hữu): sửa / huỷ bản chờ, kết thúc, lịch sử phiên bản, tạo đồng thời. Task 5 KHÔNG bind lại các câu ở đây.</summary>
[Binding]
public sealed class PhaseVersionEditSteps(PhaseApi phases, PhaseVersionApi versions, PhaseLifecycleApi lifecycle)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static DateTimeOffset At(string ddMMyyyyHHmm)
    {
        var parts = ddMMyyyyHHmm.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    // @BR-f06b-phien-ban-giao-an-026: sửa bản chờ về nội dung y hệt bản liền trước
    [When(@"^coach sửa Bản (\d+) của phase " + Q + " về bài " + Q + @" (\d+) set$")]
    public Task UpdateBack(int number, string phase, string exercise, int sets) =>
        versions.TryUpdateAsync(phase, number, content => PhaseVersionApi.WithSets(content, exercise, sets));

    // @BR-f06b-phien-ban-giao-an-013
    [When(@"^coach sửa Bản (\d+) của phase " + Q + " thành bài " + Q + @" (\d+) set, hiệu lực " + Q + "$")]
    public Task UpdateSetsAndDate(int number, string phase, string exercise, int sets, string effective) =>
        versions.TryUpdateAsync(phase, number, content => PhaseVersionApi.WithSets(content, exercise, sets), Date(effective));

    // @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-018
    [When(@"^coach sửa Bản (\d+) của phase " + Q + " thành bài " + Q + @" (\d+) set$")]
    public Task UpdateSets(int number, string phase, string exercise, int sets) =>
        versions.TryUpdateAsync(phase, number, content => PhaseVersionApi.WithSets(content, exercise, sets));

    // @BR-f06b-phien-ban-giao-an-013
    [When(@"^coach sửa ngày hiệu lực Bản (\d+) của phase " + Q + " thành " + Q + "$")]
    public Task UpdateDate(int number, string phase, string effective) =>
        versions.TryUpdateAsync(phase, number, PhaseApi.ToCommand, Date(effective));

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-020
    [When(@"^coach huỷ Bản (\d+) của phase " + Q + "$")]
    public Task Cancel(int number, string phase) => versions.TryCancelAsync(phase, number);

    // @BR-f06b-phien-ban-giao-an-014 (tiền đề BR-025)
    [Given(@"^coach đã huỷ Bản (\d+) của phase " + Q + "$")]
    public async Task Cancelled(int number, string phase)
    {
        var response = await versions.TryCancelAsync(phase, number);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // NFR-f06b-phien-ban-giao-an-002
    [When("^coach tạo đồng thời hai phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + " và " + Q + "$")]
    public Task CreateConcurrently(string phase, string exercise, int sets, string first, string second) =>
        versions.CreateConcurrentlyAsync(phase, exercise, sets, Date(first), Date(second));

    // @BR-f06b-phien-ban-giao-an-013
    [Then(@"^Bản (\d+) của phase " + Q + " có bài " + Q + @" (\d+) set, hiệu lực " + Q + "$")]
    public async Task VersionHasSetsFrom(int number, string phase, string exercise, int sets, string effective)
    {
        var detail = await versions.DetailAsync(phase, number);
        Assert.Equal((sets, Date(effective)), (PhaseVersionApi.Row(detail.Phase, exercise).Sets, detail.Version.EffectiveDate));
    }

    // @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-018 @BR-f06b-phien-ban-giao-an-026
    [Then(@"^Bản (\d+) của phase " + Q + " vẫn có bài " + Q + @" (\d+) set$")]
    public async Task VersionStillHasSets(int number, string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row((await versions.DetailAsync(phase, number)).Phase, exercise).Sets);

    // @BR-f06b-phien-ban-giao-an-013
    [Then(@"^Bản (\d+) của phase " + Q + " vẫn hiệu lực " + Q + "$")]
    public async Task VersionStillFrom(int number, string phase, string effective) =>
        Assert.Equal(Date(effective), (await versions.VersionAsync(phase, number)).EffectiveDate);

    // @BR-f06b-phien-ban-giao-an-016
    [Then(@"^Bản (\d+) của phase " + Q + " ở trạng thái chưa áp dụng$")]
    public async Task VersionNotApplied(int number, string phase) =>
        Assert.Equal(PhaseVersionStatuses.NotApplied, (await versions.VersionAsync(phase, number)).Status);

    // @BR-f06b-phien-ban-giao-an-016 @BR-f06b-phien-ban-giao-an-017
    [Then("^ngày " + Q + " của phase " + Q + @" không áp dụng Bản (\d+)$")]
    public async Task DayDoesNotApplyVersion(string day, string phase, int number) =>
        Assert.NotEqual(number, (await versions.ContentOnAsync(phase, Date(day))).VersionNumber);

    // @BR-f06b-phien-ban-giao-an-015
    [Then("^phase " + Q + " vẫn có Bản 1$")]
    public async Task StillHasVersion1(string phase) =>
        Assert.Equal(PhaseVersionStatuses.Applied, (await versions.VersionAsync(phase, 1)).Status);

    [Then("^việc sửa phiên bản bị từ chối vì phiên bản không có thay đổi$")]
    public Task UpdateRejectedNoChange() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_no_change");

    [Then("^việc sửa phiên bản bị từ chối vì ngày hiệu lực đã qua$")]
    public Task UpdateRejectedPast() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_past");

    [Then("^việc sửa phiên bản bị từ chối vì phiên bản đã có hiệu lực$")]
    public Task UpdateRejectedLocked() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_locked");

    [Then("^việc huỷ phiên bản bị từ chối vì phiên bản đã có hiệu lực$")]
    public Task CancelRejectedLocked() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_locked");

    // @BR-f06b-phien-ban-giao-an-020
    [Then("^lịch sử của phase " + Q + @" có dòng tạo Bản (\d+) hiệu lực " + Q + ", lý do " + Q + ", của " + Q + " lúc " + Q + "$")]
    public async Task HistoryCreated(string phase, int number, string effective, string reason, string actor, string at) =>
        Assert.Contains(await lifecycle.HistoryAsync(phase), r => r.Action == PhaseAudit.VersionCreated && r.VersionNumber == number
            && r.EffectiveDate == Date(effective) && r.Reason == reason && r.ActorName == actor && r.OccurredAt == At(at));

    // @BR-f06b-phien-ban-giao-an-020
    [Then("^lịch sử của phase " + Q + @" có dòng huỷ Bản (\d+) hiệu lực " + Q + " của " + Q + " lúc " + Q + "$")]
    public async Task HistoryCancelled(string phase, int number, string effective, string actor, string at) =>
        Assert.Contains(await lifecycle.HistoryAsync(phase), r => r.Action == PhaseAudit.VersionCancelled && r.VersionNumber == number
            && r.EffectiveDate == Date(effective) && r.ActorName == actor && r.OccurredAt == At(at));

    // @BR-f06b-phien-ban-giao-an-020: thao tác bị từ chối không ghi lịch sử
    [Then("^lịch sử của phase " + Q + " không thêm dòng nào$")]
    public async Task HistoryUnchanged(string phase) => Assert.Equal(versions.HistoryBefore, (await lifecycle.HistoryAsync(phase)).Count);

    // NFR-f06b-phien-ban-giao-an-002
    [Then("^một lần tạo thành công, lần còn lại bị từ chối vì xung đột$")]
    public void OneWinsOneConflicts() =>
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, versions.ConcurrentStatuses.Order());

    [Then("^phase " + Q + " có đúng một phiên bản chờ hiệu lực$")]
    public async Task ExactlyOnePending(string phase) =>
        Assert.Single(await versions.ListAsync(phase), v => v.Status == PhaseVersionStatuses.Pending);
}
