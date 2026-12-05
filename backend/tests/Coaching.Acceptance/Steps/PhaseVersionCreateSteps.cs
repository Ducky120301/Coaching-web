using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 3 sở hữu): tạo phiên bản, phiên bản dựng sẵn, nội dung theo ngày, từ chối khi tạo. Task 4–5 KHÔNG bind lại các câu ở đây.</summary>
[Binding]
public sealed class PhaseVersionCreateSteps(AcceptanceContext ctx, PhaseApi phases, PhaseVersionApi versions, PhaseLifecycleApi lifecycle,
    PlanExerciseApi plans)
{
    private const string Q = @"""([^""]*)""";

    private Dictionary<DateOnly, PhaseContentOnDto> _viewed = new();

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static Task<SavePhaseCommand> Done(SavePhaseCommand command) => Task.FromResult(command);

    // ---------- Given: phiên bản dựng sẵn (tạo thật qua API; ngày đã qua → tua lùi đồng hồ) ----------

    // @BR-f06b-phien-ban-giao-an-001 (tiền đề dùng chung): đổi ghi chú lịch tuần — khác mọi nội dung các When dùng
    [Given("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + "$")]
    public Task HasVersion(string phase, int number, string effective) =>
        versions.GivenVersionAsync(phase, number, Date(effective),
            current => Done(PhaseApi.ToCommand(current) with { ScheduleNote = $"Ghi chú lịch tuần của Bản {number}" }));

    [Given("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " với bài " + Q + @" (\d+) set$")]
    public Task HasVersionWithSets(string phase, int number, string effective, string exercise, int sets) =>
        versions.GivenVersionAsync(phase, number, Date(effective), current => versions.WithSetsAsync(current, exercise, sets));

    [Given("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " với tên " + Q + "$")]
    public Task HasVersionWithName(string phase, int number, string effective, string name) =>
        versions.GivenVersionAsync(phase, number, Date(effective), current => Done(PhaseApi.ToCommand(current) with { Name = name }));

    // ---------- When: tạo phiên bản ----------

    // @BR-f06b-phien-ban-giao-an-001
    [When("^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithSets(string phase, string exercise, int sets, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => versions.WithSetsAsync(current, exercise, sets), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-001
    [When("^coach tạo phiên bản cho phase " + Q + " với thực đơn ngày tập thêm món " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithMealItem(string phase, string item, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => versions.WithMealItemAsync(current, item), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-001
    [When("^coach tạo phiên bản cho phase " + Q + @" với chỉ tiêu bước mỗi ngày ([\d.]+) bước, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithSteps(string phase, string steps, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseVersionApi.WithSteps(current, PhaseVersionApi.ParseSteps(steps))), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-002
    [When("^coach tạo phiên bản cho phase " + Q + " với tên " + Q + ", mục tiêu " + Q + " và ghi chú lịch tuần " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithInfo(string phase, string name, string goal, string note, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { Name = name, Goal = goal, ScheduleNote = note }),
            Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-003
    [When("^coach tạo phiên bản cho phase " + Q + @" với số tuần (\d+), hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithWeeks(string phase, int weeks, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { Weeks = weeks }), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-003
    [When("^coach tạo phiên bản cho phase " + Q + " với ngày bắt đầu " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithStart(string phase, string start, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { StartDate = Date(start) }), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-026
    [When("^coach tạo phiên bản cho phase " + Q + " với nội dung y hệt Bản 1, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateSame(string phase, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current)), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-019
    [When("^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set và tên " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithSetsAndName(string phase, string exercise, int sets, string name, string effective, string reason) =>
        versions.TryCreateAsync(phase, async current => await versions.WithSetsAsync(current, exercise, sets) with { Name = name },
            Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-027: buổi hiện có giữ thứ, một buổi bỏ hết bài
    [When("^coach tạo phiên bản cho phase " + Q + " với buổi " + Q + " không còn bài nào, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithoutExercises(string phase, string session, string effective, string reason) =>
        versions.TryCreateAsync(phase,
            current => Done(PhaseApi.ToCommand(current) with
            {
                Sessions = PlanExerciseApi.Drafts(current, s => s.Name == session
                    ? []
                    : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep)).ToList(),
            }), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-027: thêm buổi có bài nhưng không xếp thứ
    [When("^coach tạo phiên bản cho phase " + Q + " với thêm buổi " + Q + " có bài nhưng chưa xếp vào thứ nào, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithUnscheduledSession(string phase, string session, string effective, string reason) =>
        versions.TryCreateAsync(phase, async current =>
        {
            var row = PlanExerciseApi.NewRow(await plans.EnsureExerciseAsync("Cable fly"));
            return PhaseApi.ToCommand(current) with
            {
                Sessions = [.. PlanExerciseApi.Drafts(current), PhaseSessionApi.NewSession(session, null, exercises: [row])],
            };
        }, Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-020
    [When("^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + " mà không ghi lý do$")]
    public Task CreateWithoutReason(string phase, string exercise, int sets, string effective) =>
        versions.TryCreateAsync(phase, current => versions.WithSetsAsync(current, exercise, sets), Date(effective), null);

    // NFR-f06b-phien-ban-giao-an-003: học viên (đăng nhập bằng step F06a "học viên … đã đăng nhập") gọi /api/admin → 403
    [When("^học viên đó gọi thao tác tạo phiên bản cho phase " + Q + "$")]
    public Task StudentCreates(string phase) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { Goal = "Thử" }), versions.Today.AddDays(1), "thử",
            lifecycle.StudentToken);

    // @BR-f06b-phien-ban-giao-an-017 NFR-f06b-phien-ban-giao-an-001
    [When("^coach xem phiên bản áp dụng của phase " + Q + " cho ngày " + Q + " và ngày " + Q + "$")]
    public async Task ViewAppliedOn(string phase, string first, string second)
    {
        _viewed = new Dictionary<DateOnly, PhaseContentOnDto>();
        foreach (var day in new[] { Date(first), Date(second) })
            _viewed[day] = await versions.ContentOnAsync(phase, day);
    }

    // ---------- Then ----------

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-012
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " đang chờ$")]
    public async Task PendingVersion(string phase, int number, string effective)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), PhaseVersionStatuses.Pending), (version.EffectiveDate, version.Status));
    }

    // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-010
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " đang áp dụng$")]
    public async Task AppliedVersion(string phase, int number, string effective)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), PhaseVersionStatuses.Applied), (version.EffectiveDate, version.Status));
    }

    // @BR-f06b-phien-ban-giao-an-001
    [Then(@"^Bản (\d+) của phase " + Q + " có thực đơn ngày tập thêm món " + Q + "$")]
    public async Task VersionHasMealItem(int number, string phase, string item)
    {
        var (food, quantity) = PhaseVersionApi.ParseMealItem(item);
        var menu = (await versions.DetailAsync(phase, number)).Phase.Menu;
        Assert.Contains(menu.Meals.SelectMany(m => m.Items), i => i.Name == food && i.Quantity == quantity);
    }

    // @BR-f06b-phien-ban-giao-an-001
    [Then(@"^Bản (\d+) của phase " + Q + @" có chỉ tiêu bước mỗi ngày ([\d.]+) bước$")]
    public async Task VersionHasSteps(int number, string phase, string steps) =>
        Assert.Equal(new TargetDto("Exact", PhaseVersionApi.ParseSteps(steps), null), (await versions.DetailAsync(phase, number)).Phase.Targets.Steps);

    // @BR-f06b-phien-ban-giao-an-002
    [Then(@"^Bản (\d+) của phase " + Q + " có tên " + Q + ", mục tiêu " + Q + " và ghi chú lịch tuần " + Q + "$")]
    public async Task VersionHasInfo(int number, string phase, string name, string goal, string note)
    {
        var content = (await versions.DetailAsync(phase, number)).Phase;
        Assert.Equal((name, goal, note), (content.Name, content.Goal, content.ScheduleNote));
    }

    // @BR-f06b-phien-ban-giao-an-007
    [Then(@"^Bản (\d+) của phase " + Q + " do " + Q + " tạo lúc " + Q + "$")]
    public async Task VersionCreatedBy(int number, string phase, string coach, string at)
    {
        var version = await versions.VersionAsync(phase, number);
        var parts = at.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal((coach, StepText.VietnamTime(parts[0], time.Hour, time.Minute)), (version.CreatedBy, version.CreatedAt.ToOffset(StepText.VietnamOffset)));
    }

    // @BR-f06b-phien-ban-giao-an-003 … 006, 008 … 010, 026, NFR-f06b-phien-ban-giao-an-003: bị từ chối → không thêm phiên bản
    [Then("^phase " + Q + " chỉ có Bản 1$")]
    public async Task OnlyVersion1(string phase) => Assert.Equal(1, Assert.Single(await versions.ListAsync(phase)).Number);

    // @BR-f06b-phien-ban-giao-an-011 @BR-f06b-phien-ban-giao-an-012
    [Then("^phase " + Q + @" có (\d+) phiên bản$")]
    public async Task VersionCount(string phase, int count) => Assert.Equal(count, (await versions.ListAsync(phase)).Count);

    // @BR-f06b-phien-ban-giao-an-004
    [Then("^phase " + Q + " không thêm phiên bản nào$")]
    public async Task NoNewVersion(string phase) => Assert.Equal(versions.CountBefore, (await versions.ListAsync(phase)).Count);

    // @BR-f06b-phien-ban-giao-an-019: "đổi tên phase" của spec viết thường giữa câu — so không phân biệt hoa thường
    [Then(@"^tóm tắt thay đổi của Bản (\d+) gồm " + Q + " và " + Q + "$")]
    public async Task SummaryHas(int number, string first, string second)
    {
        var changes = (await versions.VersionAsync(versions.LastPhase!, number)).Changes;
        foreach (var line in new[] { first, second })
            Assert.Contains(changes, c => string.Equals(c, line, StringComparison.OrdinalIgnoreCase));
    }

    // @BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-014: đọc lại qua GET …/content?date=
    [Then("^ngày " + Q + " của phase " + Q + @" áp dụng Bản (\d+)$")]
    public async Task DayAppliesVersion(string day, string phase, int number) =>
        Assert.Equal(number, (await versions.ContentOnAsync(phase, Date(day))).VersionNumber);

    // @BR-f06b-phien-ban-giao-an-018 @BR-f06b-phien-ban-giao-an-023
    [Then("^nội dung ngày " + Q + " của phase " + Q + " có bài " + Q + @" (\d+) set$")]
    public async Task DayContentHasSets(string day, string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row((await versions.ContentOnAsync(phase, Date(day))).Phase!, exercise).Sets);

    [Then("^việc tạo phiên bản bị từ chối vì phiên bản không đổi được ngày bắt đầu và số tuần$")]
    public Task RejectedDatesFixed() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_dates_fixed");

    [Then("^việc tạo phiên bản bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_not_running");

    [Then("^việc tạo phiên bản bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    [Then("^việc tạo phiên bản bị từ chối vì thiếu lý do$")]
    public Task RejectedReasonRequired() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_reason_required");

    [Then("^việc tạo phiên bản bị từ chối vì ngày hiệu lực đã qua$")]
    public Task RejectedEffectivePast() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_past");

    [Then("^việc tạo phiên bản bị từ chối vì ngày hiệu lực sau ngày kết thúc dự kiến của phase$")]
    public Task RejectedAfterEnd() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_after_end");

    [Then("^việc tạo phiên bản bị từ chối vì phase đã qua ngày kết thúc dự kiến chỉ nhận hiệu lực hôm nay$")]
    public Task RejectedOverdue() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_overdue_today_only");

    [Then("^việc tạo phiên bản bị từ chối vì đã có phiên bản cùng ngày hiệu lực$")]
    public Task RejectedDateTaken() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_date_taken");

    [Then("^việc tạo phiên bản bị từ chối vì phase đang có phiên bản chờ hiệu lực$")]
    public Task RejectedPendingExists() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_pending_exists");

    [Then("^việc tạo phiên bản bị từ chối vì phiên bản không có thay đổi$")]
    public Task RejectedNoChange() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_no_change");

    // @BR-f06b-phien-ban-giao-an-027: 400 phase.not_publishable, issues nêu đúng buổi (cùng dạng @BR-f06a-phat-hanh-vong-doi-031)
    [Then("^việc tạo phiên bản bị từ chối vì nội dung chưa đủ điều kiện phát hành, nêu buổi thiếu bài " + Q + "$")]
    public Task RejectedUnpublishableMissing(string session) => AssertNotPublishableAsync(PublishBlocker.SessionWithoutExercises, session);

    // @BR-f06b-phien-ban-giao-an-027
    [Then("^việc tạo phiên bản bị từ chối vì nội dung chưa đủ điều kiện phát hành, nêu buổi chưa xếp thứ " + Q + "$")]
    public Task RejectedUnpublishableUnscheduled(string session) => AssertNotPublishableAsync(PublishBlocker.SessionUnscheduled, session);

    private async Task AssertNotPublishableAsync(string code, string session)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.not_publishable");
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        var issue = json.RootElement.GetProperty("issues").EnumerateArray().Single(i => i.GetProperty("code").GetString() == code);
        Assert.Equal([session], issue.GetProperty("sessions").EnumerateArray().Select(x => x.GetString()!).ToArray());
    }
}
