using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06a (Task 2): cảnh báo không chặn phát hành trong "Kiểm tra trước khi phát hành" (GET …/publish-check).</summary>
[Binding]
public sealed class PhaseReadinessSteps(PhaseLifecycleApi lifecycle, PhaseApi phases, ExerciseApi exercises, MenuApi menus)
{
    private const string Q = @"""([^""]*)""";

    private PublishCheckDto Check() => lifecycle.LastCheck ?? throw new InvalidOperationException("Scenario chưa kiểm tra phase nào.");

    private IReadOnlyList<PublishCheckItemDto> Items(string code) => Check().Items.Where(i => i.Code == code).ToList();

    // ---------- Given ----------

    // @BR-f06a-phat-hanh-vong-doi-009: nháp đủ buổi và bài, khai báo N buổi mỗi tuần
    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, khai báo (\d+) buổi mỗi tuần$")]
    public Task DraftDeclaring(string student, string phase, string start, int weeks, int sessionsPerWeek) =>
        lifecycle.CreateDraftAsync(student, phase, StepText.ParseDate(start), weeks, full: true, sessionsPerWeek: sessionsPerWeek);

    // @BR-f06a-phat-hanh-vong-doi-009: chỉ giữ N buổi đầu (đều đã xếp thứ, đều có bài)
    [Given(@"^phase đó mới xếp (\d+) buổi, buổi nào cũng có bài$")]
    public async Task OnlyScheduled(int count)
    {
        var drafts = PlanExerciseApi.Drafts(await phases.GetAsync(phases.Phase)).Take(count).ToList();
        Assert.Equal(count, drafts.Count);
        Assert.All(drafts, d => Assert.True(d.Weekday is not null && d.Exercises.Count > 0));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-008: bài thư viện chưa có video, thêm vào cuối N buổi đầu của phase
    [Given("^bài " + Q + @" chưa có video mẫu trong thư viện và có ở (\d+) buổi của phase đó$")]
    public async Task ExerciseWithoutVideoIn(string exercise, int sessions)
    {
        var created = await exercises.CreateOkAsync(exercise, "Đùi trước", "Machine");
        Assert.Null(created.VideoUrl);
        var opened = await phases.GetAsync(phases.Phase);
        var targets = PhaseSessionApi.Ordered(opened).Take(sessions).Select(s => s.Id).ToHashSet();
        Assert.Equal(sessions, targets.Count);
        var drafts = PlanExerciseApi.Drafts(opened, s => targets.Contains(s.Id)
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(created.Id))
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006: coach thêm video cho bài trong thư viện (không sửa phase)
    [Given("^coach đã thêm video mẫu cho " + Q + " trong thư viện$")]
    public async Task AddLibraryVideo(string exercise)
    {
        var response = await exercises.TryUpdateAsync(exercise,
            c => c with { VideoUrl = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}" });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06a-phat-hanh-vong-doi-010
    [Given("^thực đơn của phase đó chưa có món nào$")]
    public async Task EmptyMenu()
    {
        var response = await menus.TrySaveMenuAsync(phases.Phase, _ => []);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06a-phat-hanh-vong-doi-011
    [Given("^phase đó không theo dõi chỉ số check-in nào$")]
    public async Task NoCheckInMetrics()
    {
        var response = await phases.TrySaveAsync(phases.Phase, c => c with { CheckInMetrics = [] });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- When ----------

    // @BR-f06a-phat-hanh-vong-doi-008 … 011
    [When("^coach kiểm tra phase " + Q + " trước khi phát hành$")]
    public Task Check(string phase) => lifecycle.CheckAsync(phase);

    // ---------- Then ----------

    // @BR-f06a-phat-hanh-vong-doi-008: đúng một cảnh báo cho bài, kèm Id bài (link "Thêm video")
    [Then("^kết quả kiểm tra có đúng một cảnh báo thiếu video cho " + Q + "$")]
    public void OneVideoWarning(string exercise)
    {
        var warning = Assert.Single(Items(PublishCheckCodes.ExerciseWithoutVideo));
        Assert.Equal((PublishCheckLevels.Warn, $"{exercise} chưa có video mẫu.", (Guid?)exercises.IdOf(exercise)),
            (warning.Level, warning.Text, warning.ExerciseId));
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006
    [Then("^kết quả kiểm tra không có cảnh báo thiếu video$")]
    public void NoVideoWarning() => Assert.Empty(Items(PublishCheckCodes.ExerciseWithoutVideo));

    // @BR-f06a-phat-hanh-vong-doi-009
    [Then(@"^kết quả kiểm tra có cảnh báo đã xếp (\d+) trên (\d+) buổi mỗi tuần$")]
    public void SessionsWarning(int scheduled, int declared)
    {
        var warning = Assert.Single(Items(PublishCheckCodes.SessionsMismatch));
        Assert.Equal((PublishCheckLevels.Warn, $"Lịch mới xếp {scheduled}/{declared} buổi mỗi tuần"), (warning.Level, warning.Text));
    }

    // @BR-f06a-phat-hanh-vong-doi-010
    [Then("^kết quả kiểm tra có cảnh báo thực đơn trống$")]
    public void MenuWarning() => Assert.Equal(PublishCheckLevels.Warn, Assert.Single(Items(PublishCheckCodes.MenuEmpty)).Level);

    // @BR-f06a-phat-hanh-vong-doi-011
    [Then("^kết quả kiểm tra có cảnh báo chưa theo dõi chỉ số check-in nào$")]
    public void CheckInWarning() => Assert.Equal(PublishCheckLevels.Warn, Assert.Single(Items(PublishCheckCodes.CheckInNone)).Level);

    // @BR-f06a-phat-hanh-vong-doi-008 … 011: cảnh báo không chặn — không có dòng block, canPublish = true
    [Then("^phase " + Q + " đủ điều kiện phát hành$")]
    public void Publishable(string phase)
    {
        var check = Check();
        Assert.Equal(phase, check.PhaseName);
        Assert.True(check.CanPublish);
        Assert.DoesNotContain(check.Items, i => i.Level == PublishCheckLevels.Block);
    }
}
