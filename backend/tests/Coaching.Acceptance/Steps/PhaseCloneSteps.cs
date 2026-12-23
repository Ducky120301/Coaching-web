using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Nhân bản phase — thông tin phase, học viên đích, ngày bắt đầu, chồng ngày (F05c Task 1).</summary>
[Binding]
public sealed class PhaseCloneSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseCloneApi clones, PlanImportApi import)
{
    private const string Q = @"""([^""]*)""";
    private const string Date = @"(\d\d/\d\d/\d{4})";
    private const string CloneOf = "^coach nhân bản phase " + Q + " của học viên " + Q;

    private void AssertCreated() => Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);

    private async Task CoachingAsync(string fullName)
    {
        await students.EnsureAsync(fullName);
        if ((await students.GetAsync(fullName)).CoachingStatus != "Active")
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(fullName, "Active", "Chuẩn bị kịch bản")).StatusCode);
    }

    // ---- When ----

    // @BR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-011
    [When(CloneOf + " cho học viên " + Q + ", bắt đầu " + Date + "$")]
    public async Task CloneOn(string phase, string owner, string target, string date)
    {
        await students.EnsureAsync(owner);
        await clones.TryCloneAsync(phase, target, StepText.ParseDate(date));
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ
    [When(CloneOf + " cho học viên " + Q + ", bắt đầu từ hôm qua$")]
    public async Task CloneYesterday(string phase, string owner, string target)
    {
        await students.EnsureAsync(owner);
        await clones.TryCloneAsync(phase, target, clones.Yesterday);
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu
    [When(CloneOf + " cho học viên " + Q + " mà không có ngày bắt đầu$")]
    public async Task CloneWithoutStart(string phase, string owner, string target)
    {
        await students.EnsureAsync(owner);
        await clones.TryCloneAsync(phase, target, null);
    }

    // @BR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-014: học viên đích là chủ phase nguồn
    [When(CloneOf + " cho chính học viên đó, bắt đầu " + Date + "$")]
    public Task CloneToSelf(string phase, string owner, string date) =>
        clones.TryCloneAsync(phase, owner, StepText.ParseDate(date));

    // ---- Given ----

    // @BR-f05c-nhan-ban-phase-007 (Task 2/3 dùng lại): nhân bản "phase đó" bắt đầu 08/12/2026
    [Given("^coach đã nhân bản phase đó cho học viên " + Q + "$")]
    public async Task ClonedThat(string target) => await clones.CloneOkAsync(await clones.ThatSourceAsync(), target);

    // @BR-f05c-nhan-ban-phase-007: học viên đích có sẵn N phase nháp; giữ "học viên đó"/"phase đó" của scenario
    [Given("^học viên " + Q + @" đang coaching với (\d+) phase$")]
    public async Task CoachingWithPhases(string fullName, int count)
    {
        await CoachingAsync(fullName);
        var (student, phase) = (phases.CurrentStudent, phases.CurrentPhase);
        for (var i = 1; i <= count; i++)
            Assert.Equal(HttpStatusCode.Created,
                (await phases.TryCreateAsync(fullName, PhaseApi.Command(count == 1 ? "Phase sẵn có" : $"Phase sẵn có {i}"))).StatusCode);
        (phases.CurrentStudent, phases.CurrentPhase) = (student, phase);
        Assert.Equal(count, (await phases.ListAsync(fullName)).Count);
    }

    // @BR-f05c-nhan-ban-phase-009
    [Given("^học viên " + Q + " đang coaching và chưa có phase nào$")]
    public async Task CoachingWithoutPhases(string fullName)
    {
        await CoachingAsync(fullName);
        Assert.Empty(await phases.ListAsync(fullName));
    }

    // @BR-f05c-nhan-ban-phase-015
    [Given("^học viên " + Q + " có phase nháp " + Q + @" dài (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu " + Q
        + " và ghi chú lịch tuần " + Q + "$")]
    public async Task DraftWithInfo(string fullName, string phase, int weeks, int sessionsPerWeek, string goal, string note)
    {
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName,
            new CreatePhaseCommand(phase, PhaseApi.DefaultStart, weeks, sessionsPerWeek, goal, note));
    }

    // @BR-f05c-nhan-ban-phase-015
    [Given("^học viên " + Q + " có phase nháp " + Q + " không có mục tiêu$")]
    public async Task DraftWithoutGoal(string fullName, string phase)
    {
        await students.EnsureAsync(fullName);
        Assert.Null((await phases.CreateOkAsync(fullName, PhaseApi.Command(phase))).Goal);
    }

    // ---- Then ----

    // @BR-f05c-nhan-ban-phase-005 (@web — e2e bind ở Task 6) @BR-f05c-nhan-ban-phase-012 (@manual): bản nhân bản Nháp, đúng
    // tên, bắt đầu ngày coach nhập
    [Then("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Date + "$")]
    public async Task HasCloneStartingOn(string fullName, string phase, string date)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, StepText.ParseDate(date), "Draft"), (clone.Name, clone.StartDate, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-010
    [Then("^học viên " + Q + " có phase nháp " + Q + " bắt đầu từ hôm qua$")]
    public async Task HasCloneStartingYesterday(string fullName, string phase)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, clones.Yesterday, "Draft"), (clone.Name, clone.StartDate, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-011: ngày coach nhập, không phải ngày của nguồn
    [Then("^phase nháp " + Q + " của học viên " + Q + " bắt đầu " + Date + "$")]
    public async Task CloneStartsOn(string phase, string fullName, string date)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, StepText.ParseDate(date)), (clone.Name, clone.StartDate));
        Assert.NotEqual((await phases.GetAsync(phase)).StartDate, clone.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-007
    [Then("^học viên " + Q + @" có (\d+) phase$")]
    public async Task HasCount(string fullName, int count)
    {
        AssertCreated();
        var list = await phases.ListAsync(fullName);
        Assert.Equal(count, list.Count);
        Assert.Contains(list, p => p.Id == clones.Clones[fullName]);
    }

    // @BR-f05c-nhan-ban-phase-007: nguồn không nhận thêm phase
    [Then("^học viên " + Q + " vẫn chỉ có phase " + Q + "$")]
    public async Task StillOnly(string fullName, string phase)
    {
        var only = Assert.Single(await phases.ListAsync(fullName));
        Assert.Equal((await clones.SourceIdAsync(phase), phase), (only.Id, only.Name));
    }

    // @BR-f05c-nhan-ban-phase-007: hai lần nhân bản → mỗi học viên đích đúng một phase
    [Then("^học viên " + Q + " và học viên " + Q + " mỗi người có đúng một phase nháp " + Q + "$")]
    public async Task EachHasOne(string first, string second, string phase)
    {
        AssertCreated();
        foreach (var fullName in new[] { first, second })
        {
            var only = Assert.Single(await phases.ListAsync(fullName));
            Assert.Equal((clones.Clones[fullName], phase, "Draft"), (only.Id, only.Name, only.Status));
        }
        Assert.NotEqual(clones.Clones[first], clones.Clones[second]);
    }

    // @BR-f05c-nhan-ban-phase-008
    [Then("^học viên " + Q + " có thêm một phase nháp bắt đầu " + Date + "$")]
    public async Task HasOneMoreDraft(string fullName, string date)
    {
        AssertCreated();
        var list = await phases.ListAsync(fullName);
        Assert.Equal(clones.CountsBefore[fullName] + 1, list.Count);
        var clone = Assert.Single(list, p => p.Id == clones.Clones[fullName]);
        Assert.Equal(("Draft", StepText.ParseDate(date)), (clone.Status, clone.StartDate));
    }

    // @BR-f05c-nhan-ban-phase-008: nguồn còn nguyên trong cùng chương trình với bản
    [Then("^phase " + Q + " vẫn còn trong chương trình của học viên đó$")]
    public async Task SourceStillInProgram(string phase)
    {
        var sourceId = await clones.SourceIdAsync(phase);
        Assert.Contains(await phases.ListAsync(phases.Student), p => p.Id == sourceId && p.Name == phase);
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(phases.Student));
    }

    // @BR-f05c-nhan-ban-phase-009: chương trình tạo ngầm, chứa đúng bản nhân bản ở trạng thái Nháp
    [Then("^chương trình của học viên " + Q + " có đúng 1 phase, ở trạng thái Nháp$")]
    public async Task ProgramHasOneDraft(string fullName)
    {
        AssertCreated();
        var only = Assert.Single(await phases.ListAsync(fullName));
        Assert.Equal((clones.Clones[fullName], "Draft"), (only.Id, only.Status));
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(fullName));
    }

    // @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-012 (@manual)
    [Then("^phase không được nhân bản vì (học viên đã kết thúc coaching|thiếu ngày bắt đầu|trùng ngày với phase đã lên lịch)$")]
    public Task NotCloned(string reason) => reason switch
    {
        "học viên đã kết thúc coaching" => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended"),
        "thiếu ngày bắt đầu" => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.start_required"),
        _ => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.overlaps"),
    };

    // @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-010 (và F15 BR-005)
    [Then("^học viên " + Q + " không có thêm phase nào$")]
    public async Task NoNewPhase(string fullName)
    {
        // Dùng chung câu với F15 (import giáo án): scenario import không có bản nhân bản.
        if (import.CurrentStudent == fullName)
        {
            Assert.Equal(import.PhasesBefore, await import.PhaseCountAsync(fullName));
            return;
        }
        Assert.False(clones.Clones.ContainsKey(fullName));
        Assert.Equal(clones.CountsBefore[fullName], (await phases.ListAsync(fullName)).Count);
    }

    // @BR-f05c-nhan-ban-phase-014
    [Then("^phase mới của học viên " + Q + " có tên " + Q + "$")]
    public async Task CloneNamed(string fullName, string phase)
    {
        AssertCreated();
        Assert.Equal(phase, (await clones.CloneOfAsync(fullName)).Name);
    }

    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-008: trùng tên được
    [Then("^học viên " + Q + " có hai phase cùng tên " + Q + "$")]
    public async Task TwoWithSameName(string fullName, string phase)
    {
        AssertCreated();
        var list = await phases.ListAsync(fullName);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(phase, p.Name));
        Assert.Equal(new[] { await clones.SourceIdAsync(phase), clones.Clones[fullName] }.Order(), list.Select(p => p.Id).Order());
    }

    // @BR-f05c-nhan-ban-phase-015
    [Then("^phase nháp " + Q + " của học viên " + Q + @" dài (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu " + Q
        + " và ghi chú lịch tuần " + Q + "$")]
    public async Task CloneHasInfo(string phase, string fullName, int weeks, int sessionsPerWeek, string goal, string note)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, weeks, sessionsPerWeek, goal, note),
            (clone.Name, clone.Weeks, clone.SessionsPerWeek, clone.Goal, clone.ScheduleNote));
    }

    // @BR-f05c-nhan-ban-phase-015
    [Then("^phase nháp " + Q + " của học viên " + Q + " không có mục tiêu$")]
    public async Task CloneHasNoGoal(string phase, string fullName)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal(phase, clone.Name);
        Assert.Null(clone.Goal);
    }

    // @BR-f05c-nhan-ban-phase-009 (@manual — bind sẵn)
    [Then("^học viên " + Q + " có phase " + Q + " ở trạng thái Nháp$")]
    public async Task HasPhaseInDraft(string fullName, string phase)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, "Draft"), (clone.Name, clone.Status));
    }
}
