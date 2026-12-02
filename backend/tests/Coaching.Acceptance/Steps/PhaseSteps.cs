using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    private const string Day = "(" + PlanText.WeekdayPattern + ")";

    private DateOnly Yesterday => StepText.VietnamDate(ctx.Clock.GetUtcNow()).AddDays(-1);

    private async Task StudentAsync(string fullName, string status)
    {
        await students.EnsureAsync(fullName);
        phases.CurrentStudent = fullName;
        if ((await students.GetAsync(fullName)).CoachingStatus != status)
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(fullName, status, "Chuẩn bị kịch bản")).StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002 (dùng lại ở BR-010, 011, 012, 029, 030, 031)
    [Given(@"^học viên ""([^""]*)"" (?:đã có|đang có|có) phase nháp ""([^""]*)""$")]
    public async Task HasDraft(string fullName, string phaseName)
    {
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName));
    }

    [Given(@"^học viên ""([^""]*)"" đang coaching$")]
    public Task IsCoaching(string fullName) => StudentAsync(fullName, "Active");

    // @BR-f05a-phase-buoi-tap-031
    [Given(@"^học viên ""([^""]*)"" đang tạm dừng coaching$")]
    public Task IsPaused(string fullName) => StudentAsync(fullName, "Paused");

    // @BR-f05a-phase-buoi-tap-031
    [Given(@"^học viên ""([^""]*)"" đã kết thúc coaching$")]
    public Task HasEnded(string fullName) => StudentAsync(fullName, "Ended");

    // @BR-f05a-phase-buoi-tap-006
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" bắt đầu " + Day + @" (\d\d/\d\d/\d{4}), dài (\d+) tuần$")]
    public async Task HasDraftStartingOn(string fullName, string phaseName, string weekday, string date, int weeks)
    {
        var start = StepText.ParseDate(date);
        Assert.Equal(PlanText.Weekday(weekday), PlanText.WeekdayOf(start)); // living doc ghi đúng thứ của ngày
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName) with { StartDate = start, Weeks = weeks });
    }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-031
    [When(@"^coach tạo (?:thêm )?phase ""([^""]*)"" cho học viên đó$")]
    public Task Create(string phaseName) => phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName));

    // @BR-f05a-phase-buoi-tap-003
    [When(@"^coach tạo phase với tên trống cho học viên đó$")]
    public Task CreateBlankName() => phases.TryCreateAsync(phases.Student, PhaseApi.Command("   "));

    // @BR-f05a-phase-buoi-tap-003
    [When(@"^coach tạo phase có tên dài (\d+) ký tự cho học viên đó$")]
    public Task CreateLongName(int length) => phases.TryCreateAsync(phases.Student, PhaseApi.Command(new string('a', length)));

    // @BR-f05a-phase-buoi-tap-004
    [When(@"^coach tạo phase ""([^""]*)"" cho học viên đó bắt đầu từ hôm qua$")]
    public Task CreateStartingYesterday(string phaseName) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { StartDate = Yesterday });

    // @BR-f05a-phase-buoi-tap-004
    [When(@"^coach tạo phase ""([^""]*)"" cho học viên đó mà không có ngày bắt đầu$")]
    public Task CreateWithoutStart(string phaseName) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { StartDate = null });

    // @BR-f05a-phase-buoi-tap-005
    [When(@"^coach tạo phase ""([^""]*)"" dài (\d+) tuần cho học viên đó$")]
    public Task CreateWithWeeks(string phaseName, int weeks) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { Weeks = weeks });

    // @BR-f05a-phase-buoi-tap-007
    [When(@"^coach tạo phase ""([^""]*)"" bắt đầu (\d\d/\d\d/\d{4}), dài (\d+) tuần cho học viên đó$")]
    public Task CreateStartingWithWeeks(string phaseName, string date, int weeks) =>
        phases.TryCreateAsync(phases.Student,
            PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date), Weeks = weeks });

    // @BR-f05a-phase-buoi-tap-006
    private PhaseDetailDto? _viewed;

    [When(@"^coach xem các tuần của phase ""([^""]*)""$")]
    public async Task ViewWeeks(string phaseName) => _viewed = await phases.GetAsync(phaseName);

    [Then(@"^tuần 1 là (\d\d/\d\d)–(\d\d/\d\d) và tuần 2 là (\d\d/\d\d)–(\d\d/\d\d)$")]
    public void FirstTwoWeeks(string start1, string end1, string start2, string end2)
    {
        string Text(DateOnly d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);
        var weeks = _viewed!.WeekRanges;
        Assert.Equal((1, start1, end1), (weeks[0].Number, Text(weeks[0].Start), Text(weeks[0].End)));
        Assert.Equal((2, start2, end2), (weeks[1].Number, Text(weeks[1].Start), Text(weeks[1].End)));
    }

    // @BR-f05a-phase-buoi-tap-001
    [Then(@"^học viên ""([^""]*)"" có một chương trình gồm hai phase ""([^""]*)"" và ""([^""]*)""$")]
    public async Task OneProgramWithTwoPhases(string fullName, string first, string second)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(fullName));
        Assert.Equal(new[] { first, second }.Order(), (await phases.ListAsync(fullName)).Select(p => p.Name).Order());
    }

    // @BR-f05a-phase-buoi-tap-002
    [Then(@"^phase ""([^""]*)"" ở trạng thái Nháp$")]
    public async Task IsDraft(string phaseName) => Assert.Equal("Draft", (await phases.GetAsync(phaseName)).Status);

    // @BR-f05a-phase-buoi-tap-002 (dùng lại ở BR-009)
    [Then(@"^học viên ""([^""]*)"" có hai phase nháp$")]
    public async Task HasTwoDrafts(string fullName)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var list = await phases.ListAsync(fullName);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(fullName));
    }

    // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-031
    [Then(@"^học viên ""([^""]*)"" có phase (?:nháp )?""([^""]*)""$")]
    public async Task HasPhase(string fullName, string phaseName)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var item = Assert.Single(await phases.ListAsync(fullName), p => p.Name == phaseName);
        Assert.Equal("Draft", item.Status);
    }

    // @BR-f05a-phase-buoi-tap-003
    [Then("phase không được lưu vì thiếu tên phase")]
    public Task NameMissing() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.name_required");

    // @BR-f05a-phase-buoi-tap-003
    [Then("phase không được lưu vì tên phase quá 100 ký tự")]
    public Task NameTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.name_too_long");

    // @BR-f05a-phase-buoi-tap-004
    [Then(@"^phase ""([^""]*)"" được lưu với ngày bắt đầu là hôm qua$")]
    public async Task StartsYesterday(string phaseName) =>
        Assert.Equal(Yesterday, (await phases.GetAsync(phaseName)).StartDate);

    // @BR-f05a-phase-buoi-tap-004
    [Then("phase không được lưu vì thiếu ngày bắt đầu")]
    public Task StartMissing() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.start_required");

    // @BR-f05a-phase-buoi-tap-005
    [Then(@"^phase ""([^""]*)"" có (\d+) tuần$")]
    public async Task HasWeeks(string phaseName, int weeks)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(weeks, phase.Weeks);
        Assert.Equal(weeks, phase.WeekRanges.Count);
    }

    // @BR-f05a-phase-buoi-tap-005
    [Then("phase không được lưu vì số tuần phải từ 1 đến 52")]
    public Task WeeksOutOfRange() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.weeks_out_of_range");

    // @BR-f05a-phase-buoi-tap-007
    [Then(@"^phase ""([^""]*)"" kết thúc ngày (\d\d/\d\d/\d{4})$")]
    public async Task EndsOn(string phaseName, string date) =>
        Assert.Equal(StepText.ParseDate(date), (await phases.GetAsync(phaseName)).EndDate);

    // @BR-f05a-phase-buoi-tap-031
    [Then("phase không được tạo vì học viên đã kết thúc coaching")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");
}
