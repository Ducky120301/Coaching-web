using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 5 sở hữu): nội dung phase theo phiên bản áp dụng, phase đã kết thúc, nhân bản lấy bản mới nhất.</summary>
[Binding]
public sealed class PhaseVersionReadSteps(AcceptanceContext ctx, PhaseApi phases, PhaseVersionApi versions, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";

    private string? _cloneTarget;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // @BR-f06b-phien-ban-giao-an-025 (tiền đề): phase đã kết thúc với Bản 1 → 3 đều đã áp dụng
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc với Bản 1, Bản 2 và Bản 3 đều đã áp dụng, Bản 3 có bài " + Q + @" (\d+) set$")]
    public Task EndedWithThreeVersions(string student, string phase, string exercise, int sets) =>
        versions.CreateEndedWithThreeVersionsAsync(student, phase, exercise, sets);

    // @BR-f06b-phien-ban-giao-an-023: coach mở màn Giáo án (danh sách — áp bản tới hạn khi đọc)
    [When("^coach xem phase đang chạy của học viên " + Q + "$")]
    public Task ViewRunningPhase(string student) => phases.ListAsync(student);

    // @BR-f06b-phien-ban-giao-an-025
    [When("^coach nhân bản phase " + Q + " cho học viên " + Q + " bắt đầu " + Q + "$")]
    public async Task Clone(string source, string target, string start)
    {
        _cloneTarget = target;
        await clones.TryCloneAsync(source, target, Date(start));
    }

    // @BR-f06b-phien-ban-giao-an-023: tên trên danh sách và chi tiết phase hôm nay = tên của bản đang áp dụng
    [Then("^phase đang chạy của học viên " + Q + " hôm nay có tên " + Q + "$")]
    public async Task RunningPhaseNamed(string student, string name)
    {
        var running = Assert.Single(await phases.ListAsync(student), p => p.Status == "Running");
        Assert.Equal(name, running.Name);
        Assert.Equal(name, (await phases.GetAsync(phases.Ids.Single(kv => kv.Value == running.Id).Key)).Name);
    }

    // @BR-f06b-phien-ban-giao-an-024
    [Then("^nội dung hiện tại của phase " + Q + " có bài " + Q + @" (\d+) set$")]
    public async Task CurrentContentHasSets(string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row(await phases.GetAsync(phase), exercise).Sets);

    // @BR-f06b-phien-ban-giao-an-025
    [Then("^học viên " + Q + " có phase nháp mới với bài " + Q + @" (\d+) set$")]
    public async Task CloneHasSets(string student, string exercise, int sets)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.Created, await ctx.LastResponse.Content.ReadAsStringAsync());
        var clone = await clones.CloneOfAsync(student);
        Assert.Equal(("Draft", sets), (clone.Status, PhaseVersionApi.Row(clone, exercise).Sets));
    }

    // @BR-f06b-phien-ban-giao-an-025: bản nhân bản không mang theo phiên bản nào
    [Then("^phase nháp mới đó không có phiên bản nào$")]
    public async Task CloneHasNoVersion() => Assert.Empty(await versions.ListAsync(clones.Clones[_cloneTarget!]));
}
