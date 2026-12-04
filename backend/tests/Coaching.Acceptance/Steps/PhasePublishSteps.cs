using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06a (Task 1): dựng phase nháp, phát hành, lý do từ chối phát hành. Task 2 thêm cảnh báo ở PhaseReadinessSteps.</summary>
[Binding]
public sealed class PhasePublishSteps(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, PhaseApi phases, PlanExerciseApi planExercises)
{
    private const string Q = @"""([^""]*)""";
    private const string Day = "(Thứ Hai|Thứ Ba|Thứ Tư|Thứ Năm|Thứ Sáu|Thứ Bảy|Chủ nhật)";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static string DayMonth(string ddMMyyyy) => Date(ddMMyyyy).ToString("dd/MM", CultureInfo.InvariantCulture);

    // ---------- Given: phase nháp ----------

    // @BR-f06a-phat-hanh-vong-doi-001 (tiền đề dùng chung mọi Rule): nháp đủ buổi và bài (5 buổi × 1 bài + 1 bữa)
    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, đủ buổi và bài$")]
    public Task FullDraft(string student, string phase, string start, int weeks) =>
        lifecycle.CreateDraftAsync(student, phase, Date(start), weeks);

    [Given("^học viên đó có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, đủ buổi và bài$")]
    public Task ThatStudentFullDraft(string phase, string start, int weeks) =>
        lifecycle.CreateDraftAsync(phases.Student, phase, Date(start), weeks);

    // @BR-f06a-phat-hanh-vong-doi-003: nháp chưa có buổi (buổi do step sau thêm)
    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần$")]
    public Task EmptyDraft(string student, string phase, string start, int weeks) =>
        lifecycle.CreateDraftAsync(student, phase, Date(start), weeks, full: false);

    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + " chưa có buổi nào$")]
    public Task DraftWithoutSessions(string student, string phase, string start) =>
        lifecycle.CreateDraftAsync(student, phase, Date(start), 4, full: false);

    // @BR-f06a-phat-hanh-vong-doi-003: phase chỉ có một buổi xếp vào một thứ, đủ N bài
    [Given("^phase đó chỉ có buổi " + Q + " xếp vào " + Day + @" với (\d+) bài$")]
    public async Task OnlySession(string session, string weekday, int count)
    {
        var rows = new List<SessionExerciseDraft>();
        for (var i = 1; i <= count; i++)
            rows.Add(PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync($"{session} {i}")));
        await lifecycle.SaveSessionsAsync(phases.Phase,
            [PhaseSessionApi.NewSession(session, PhaseSessionApi.Weekday(weekday), exercises: rows)]);
    }

    // @BR-f06a-phat-hanh-vong-doi-004: hai buổi đã xếp thứ bị bỏ hết bài
    [Given("^buổi " + Q + " xếp " + Day + " và buổi " + Q + " xếp " + Day + " của phase đó chưa có bài nào$")]
    public async Task SessionsWithoutExercises(string first, string firstDay, string second, string secondDay)
    {
        var opened = await phases.GetAsync(phases.Phase);
        Assert.Equal(PhaseSessionApi.Weekday(firstDay), opened.Sessions.Single(s => s.Name == first).Weekday);
        Assert.Equal(PhaseSessionApi.Weekday(secondDay), opened.Sessions.Single(s => s.Name == second).Weekday);
        var drafts = PlanExerciseApi.Drafts(opened, s => s.Name == first || s.Name == second
            ? Enumerable.Empty<SessionExerciseDraft>()
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-005: thêm buổi có bài nhưng chưa xếp thứ
    [Given("^phase đó có buổi " + Q + " có bài nhưng chưa xếp vào thứ nào$")]
    public async Task UnscheduledSession(string session)
    {
        var opened = await phases.GetAsync(phases.Phase);
        var drafts = PlanExerciseApi.Drafts(opened).ToList();
        drafts.Add(PhaseSessionApi.NewSession(session, null,
            exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync("Rowing machine"))]));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-007: tiền đề — phát hành qua API (hành động thật, có lịch sử)
    [Given("^coach đã phát hành phase " + Q + "$")]
    public Task AlreadyPublished(string phase) => lifecycle.PublishOkAsync(phase);

    // ---------- When ----------

    // @BR-f06a-phat-hanh-vong-doi-001 … 007, 012 … 014, 022, 034
    [When("^coach phát hành phase " + Q + "$")]
    public Task Publish(string phase) => lifecycle.TryPublishAsync(phase);

    // ---------- Then: từ chối ----------

    // @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-022
    [Then("^việc phát hành bị từ chối vì phase không còn là nháp$")]
    public Task RejectedNotDraft() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.publish_not_draft");

    // @BR-f06a-phat-hanh-vong-doi-002
    [Then("^việc phát hành bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f06a-phat-hanh-vong-doi-003
    [Then("^việc phát hành bị từ chối vì phase chưa có buổi tập$")]
    public Task RejectedNoSessions() => AssertBlockedAsync(PublishBlocker.NoSessions);

    // @BR-f06a-phat-hanh-vong-doi-004: một lỗi nêu MỌI buổi thiếu bài
    [Then("^việc phát hành bị từ chối, nêu các buổi thiếu bài " + Q + " và " + Q + "$")]
    public async Task RejectedEmptySessions(string first, string second)
    {
        var issue = await AssertBlockedAsync(PublishBlocker.SessionWithoutExercises);
        Assert.Contains(first, issue.Sessions);
        Assert.Contains(second, issue.Sessions);
    }

    // @BR-f06a-phat-hanh-vong-doi-005
    [Then("^việc phát hành bị từ chối, nêu buổi chưa xếp thứ " + Q + "$")]
    public async Task RejectedUnscheduled(string session) =>
        Assert.Contains(session, (await AssertBlockedAsync(PublishBlocker.SessionUnscheduled)).Sessions);

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): 409 phase.running_exists, câu chữ nêu tên phase đang chạy
    [Then("^việc phát hành bị từ chối vì phase " + Q + " đang chạy$")]
    public async Task RejectedRunningExists(string running)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Equal($"Phase {running} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.",
            await PhaseLifecycleApi.TitleAsync(ctx.LastResponse!));
    }

    // @BR-f06a-phat-hanh-vong-doi-007: 409 phase.overlaps, câu chữ F05a nêu tên + khoảng ngày (dd/MM) của phase bị chồng
    [Then("^việc phát hành bị từ chối vì chồng ngày phase " + Q + " từ " + Q + " đến " + Q + "$")]
    public async Task RejectedOverlap(string phase, string from, string to)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal($"Trùng ngày với phase {phase} ({DayMonth(from)}–{DayMonth(to)}).",
            await PhaseLifecycleApi.TitleAsync(ctx.LastResponse!));
    }

    private async Task<PublishIssueDto> AssertBlockedAsync(string code)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.not_publishable");
        return Assert.Single(await PhaseLifecycleApi.IssuesAsync(ctx.LastResponse!), issue => issue.Code == code);
    }
}
