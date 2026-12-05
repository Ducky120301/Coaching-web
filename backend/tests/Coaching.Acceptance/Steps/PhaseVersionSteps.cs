using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 2 sở hữu): tiền đề phase Đang chạy / Đã lên lịch có bài, đọc phiên bản, Bản 1. Task 3–5 KHÔNG bind lại các câu ở đây.</summary>
[Binding]
public sealed class PhaseVersionSteps(PhaseApi phases, PhaseVersionApi versions)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // @BR-f06b-phien-ban-giao-an-021 (tiền đề dùng chung F06b): phase Đang chạy có Bản 1 hiệu lực ngày bắt đầu
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, bài " + Q + @" (\d+) set$")]
    public Task HasRunningWithExercise(string student, string phase, string start, int weeks, string exercise, int sets) =>
        versions.CreateRunningAsync(student, phase, Date(start), weeks, exercise, sets);

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, bài " + Q + @" (\d+) set$")]
    public Task ThatStudentHasRunningWithExercise(string phase, string start, int weeks, string exercise, int sets) =>
        versions.CreateRunningAsync(phases.Student, phase, Date(start), weeks, exercise, sets);

    // @BR-f06b-phien-ban-giao-an-021: phase Đã lên lịch, chương trình chưa có phase chạy
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + ", bài " + Q + @" (\d+) set, và không có phase nào đang chạy$")]
    public Task HasScheduledWithExercise(string student, string phase, string start, string exercise, int sets) =>
        versions.CreateScheduledAsync(student, phase, Date(start), exercise, sets);

    // @BR-f06b-phien-ban-giao-an-021: sửa phase Đã lên lịch (F06a cho phép) trước khi tự chạy
    [Given("^coach đã sửa phase " + Q + " thành bài " + Q + @" (\d+) set$")]
    public async Task EditedScheduled(string phase, string exercise, int sets)
    {
        var current = await phases.GetAsync(phase);
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = PhaseVersionApi.SessionsWithSets(current, exercise, sets) },
            current);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06b-phien-ban-giao-an-022
    [When("^coach xem các phiên bản của phase " + Q + "$")]
    public Task ViewVersions(string phase) => versions.ListAsync(phase);

    // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-019
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + ", lý do " + Q + ", tóm tắt " + Q + "$")]
    public async Task VersionWithSummary(string phase, int number, string effective, string reason, string summary)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), reason), (version.EffectiveDate, version.Reason));
        Assert.Equal(new[] { summary }, version.Changes);
    }

    // @BR-f06b-phien-ban-giao-an-021
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + ", lý do " + Q + "$")]
    public async Task VersionWithReason(string phase, int number, string effective, string reason)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), reason), (version.EffectiveDate, version.Reason));
    }

    // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-018: nội dung bản chụp của phiên bản
    [Then(@"^Bản (\d+) của phase " + Q + " có bài " + Q + @" (\d+) set$")]
    public async Task VersionHasSets(int number, string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row((await versions.DetailAsync(phase, number)).Phase, exercise).Sets);

    // @BR-f06b-phien-ban-giao-an-022
    [Then("^phase " + Q + " không có phiên bản nào$")]
    public async Task NoVersions(string phase) => Assert.Empty(await versions.ListAsync(phase));
}
