using System.Text.Json;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewActivityApiTests(ApiFactory factory)
{
    // @BR-f09-review-tuan-059: mỗi bản nộp và mỗi hành động coach là một hoạt động; nháp không là hoạt động
    [Fact]
    public async Task BR059_Each_version_and_coach_action_is_an_activity()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var client = $"/api/client/me/reviews/{world.PhaseId}/2";
        var admin = $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2";
        await world.Student.PostJsonAsync<JsonElement>(client + "/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        await world.Coach.PostJsonAsync<JsonElement>(admin + "/more-info", new { number = 1, items = new[] { "A" } });
        await world.Student.PostJsonAsync<JsonElement>(client + "/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });
        await world.Coach.PostJsonAsync<JsonElement>(admin + "/response", new { number = 2, weekComment = "Tốt.", exercises = Array.Empty<object>() });

        var activities = await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}/activities");

        var kinds = activities.EnumerateArray().Select(a => a.GetProperty("kind").GetString()).Where(k => k!.StartsWith("review", StringComparison.Ordinal)).ToList();
        Assert.Equal(["reviewResponded", "reviewSubmitted", "reviewMoreInfo", "reviewSubmitted"], kinds);
    }
}
