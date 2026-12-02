using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Lưu nháp (PUT), chồng ngày, xoá phase — F05a Task 2; cùng các scenario cần PUT của Rule 010, 011, 031.</summary>
[Binding]
public sealed class PhaseDraftSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    private readonly PhaseDetailDto?[] _places = new PhaseDetailDto?[2];
    private string? _scheduleNote;

    // @BR-f05a-phase-buoi-tap-009
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" bắt đầu (\d\d/\d\d/\d{4})$")]
    public async Task HasDraftFrom(string fullName, string phaseName, string date)
    {
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date) });
    }

    // @BR-f05a-phase-buoi-tap-009 (BR-f05a-phase-buoi-tap-008 dùng câu này ở 2 scenario @manual)
    [When(@"^coach tạo phase nháp ""([^""]*)"" bắt đầu (\d\d/\d\d/\d{4}) cho học viên đó$")]
    public Task CreateDraftFrom(string phaseName, string date) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date) });

    // @BR-f05a-phase-buoi-tap-010
    [When(@"^coach đặt mục tiêu ""([^""]*)"" cho phase đó$")]
    public Task SetGoal(string goal) => phases.TrySaveAsync(phases.Phase, c => c with { Goal = goal });

    // @BR-f05a-phase-buoi-tap-010
    [When(@"^coach đặt mục tiêu dài (\d+) ký tự cho phase đó$")]
    public Task SetLongGoal(int length) => phases.TrySaveAsync(phases.Phase, c => c with { Goal = new string('g', length) });

    // @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-029 (không kiểm LastResponse: BR-029 gọi sau một lần lưu bị từ chối)
    [Then(@"^phase ""([^""]*)"" có mục tiêu ""([^""]*)""$")]
    public async Task HasGoal(string phaseName, string goal) => Assert.Equal(goal, (await phases.GetAsync(phaseName)).Goal);

    // @BR-f05a-phase-buoi-tap-010
    [Then("phase không được lưu vì mục tiêu quá 200 ký tự")]
    public Task GoalTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.goal_too_long");

    // @BR-f05a-phase-buoi-tap-011
    [When(@"^coach ghi chú lịch tuần ""([^""]*)"" cho phase đó$")]
    public Task SetScheduleNote(string note)
    {
        _scheduleNote = note;
        return phases.TrySaveAsync(phases.Phase, c => c with { ScheduleNote = note });
    }

    // @BR-f05a-phase-buoi-tap-011
    [When(@"^coach ghi chú lịch tuần dài (\d+) ký tự cho phase đó$")]
    public Task SetLongScheduleNote(int length) =>
        phases.TrySaveAsync(phases.Phase, c => c with { ScheduleNote = new string('n', length) });

    // @BR-f05a-phase-buoi-tap-011
    [Then(@"^phase ""([^""]*)"" có ghi chú lịch tuần đó$")]
    public async Task HasThatScheduleNote(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(_scheduleNote, (await phases.GetAsync(phaseName)).ScheduleNote);
    }

    // @BR-f05a-phase-buoi-tap-011
    [Then("phase không được lưu vì ghi chú lịch tuần quá 2000 ký tự")]
    public Task ScheduleNoteTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.note_too_long");

    // @BR-f05a-phase-buoi-tap-031
    [Given("học viên đó đã kết thúc coaching")]
    public async Task ThatStudentEnded() =>
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(phases.Student, "Ended", "Hết gói")).StatusCode);

    // @BR-f05a-phase-buoi-tap-031
    [When(@"^coach đổi tên phase ""([^""]*)"" thành ""([^""]*)""$")]
    public Task Rename(string phaseName, string newName) => phases.TrySaveAsync(phaseName, c => c with { Name = newName });

    // @BR-f05a-phase-buoi-tap-031
    [Then("phase không được lưu vì học viên đã kết thúc coaching")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f05a-phase-buoi-tap-029: hai nơi cùng giữ version lúc mở
    [Given(@"^coach mở phase ""([^""]*)"" ở hai nơi$")]
    public async Task OpenTwice(string phaseName)
    {
        phases.CurrentPhase = phaseName;
        _places[0] = await phases.GetAsync(phaseName);
        _places[1] = await phases.GetAsync(phaseName);
    }

    // @BR-f05a-phase-buoi-tap-029
    [Given(@"^nơi thứ nhất đã lưu phase với mục tiêu ""([^""]*)""$")]
    public async Task FirstPlaceSaved(string goal) =>
        Assert.Equal(HttpStatusCode.OK, (await phases.TrySaveAsync(phases.Phase, c => c with { Goal = goal }, _places[0])).StatusCode);

    // @BR-f05a-phase-buoi-tap-029: nơi thứ hai vẫn gửi version lúc mở (đã cũ)
    [When(@"^nơi thứ hai lưu phase với mục tiêu ""([^""]*)""$")]
    public Task SecondPlaceSaves(string goal) => phases.TrySaveAsync(phases.Phase, c => c with { Goal = goal }, _places[1]);

    // @BR-f05a-phase-buoi-tap-029
    [Then("thay đổi của nơi thứ hai bị từ chối vì phase vừa được lưu ở nơi khác")]
    public Task SecondPlaceRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_conflict");

    // @BR-f05a-phase-buoi-tap-030
    [When(@"^coach xoá phase ""([^""]*)""$")]
    public Task Delete(string phaseName) => phases.TryDeleteAsync(phaseName);

    // @BR-f05a-phase-buoi-tap-030
    [Then(@"^chương trình của học viên ""([^""]*)"" không còn phase ""([^""]*)""$")]
    public async Task ProgramNoLongerHas(string fullName, string phaseName)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        Assert.DoesNotContain(await phases.ListAsync(fullName), p => p.Name == phaseName);
        Assert.Equal(HttpStatusCode.NotFound, await phases.GetStatusAsync(phaseName));
    }
}
