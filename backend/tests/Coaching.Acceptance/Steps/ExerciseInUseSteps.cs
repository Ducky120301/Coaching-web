using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class ExerciseInUseSteps(AcceptanceContext ctx, PhaseSessionApi phases, ExerciseApi exercises, StudentApi coach)
{
    private readonly Dictionary<string, Guid> _deleted = new();

    // @BR-f05a-phase-buoi-tap-033: tiền đề — đúng một phase của scenario có bài này
    [Given(@"^đó là phase duy nhất có bài ""([^""]*)""$")]
    public async Task OnlyPhaseWith(string exercise)
    {
        var id = exercises.IdOf(exercise);
        Assert.Single(await phases.AllAsync(), p => p.Sessions.Any(s => s.Exercises.Any(e => e.ExerciseId == id)));
    }

    // @BR-f05a-phase-buoi-tap-033
    [Given(@"^coach đã xoá phase ""([^""]*)""$")]
    public async Task PhaseDeleted(string phase)
    {
        var found = await phases.NamedAsync(phase);
        var response = await ctx.SendJsonAsync(HttpMethod.Delete, $"{PhaseSessionApi.PhasesUrl}/{found.Id}", null, coach.AdminToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-033
    [When(@"^coach xoá bài ""([^""]*)"" khỏi thư viện$")]
    public async Task DeleteFromLibrary(string name)
    {
        _deleted[name] = exercises.IdOf(name);
        await exercises.TryDeleteAsync(name);
    }

    // @BR-f05a-phase-buoi-tap-033: 409 exercise.in_use, bài vẫn còn trong thư viện
    [Then(@"^bài không bị xoá vì đang có trong giáo án$")]
    public async Task NotDeleted()
    {
        await coach.AssertErrorAsync(HttpStatusCode.Conflict, "exercise.in_use");
        using var response = await exercises.TryGetAsync(_deleted.Values.Single());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-033: câu báo gợi ý ẩn bài
    [Then(@"^coach được gợi ý ẩn bài đó$")]
    public async Task SuggestedToHide()
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal("Bài đang có trong giáo án, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    // @BR-f05a-phase-buoi-tap-033: bài đã xoá (Id lúc xoá) không còn
    [Then(@"^thư viện không còn bài ""([^""]*)""$")]
    public async Task LibraryNoLongerHas(string name)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        using var response = await exercises.TryGetAsync(_deleted[name]);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("exercise.not_found", await StudentApi.ErrorCodeAsync(response));
    }
}
