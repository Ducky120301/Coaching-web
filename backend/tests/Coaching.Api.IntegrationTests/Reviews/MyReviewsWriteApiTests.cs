using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class MyReviewsWriteApiTests(ApiFactory factory)
{
    private static object Submit(int basedOn, int stress = 4) => new { basedOn, stress, videos = Array.Empty<object>() };

    private static async Task<(HttpStatusCode Status, string? Code)> ErrorOf(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body.TryGetProperty("code", out var code) ? code.GetString() : null);
    }

    // @BR-f09-review-tuan-018: nộp xoá nháp
    [Fact]
    public async Task BR018_Submit_removes_draft()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/draft", new { stress = 4, videos = Array.Empty<object>() });

        var review = await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0, 5));

        Assert.False(review.GetProperty("hasDraft").GetBoolean());
        Assert.Equal(("Submitted", 1, 5), (review.GetProperty("status").GetString(), review.GetProperty("latestNumber").GetInt32(),
            review.GetProperty("form").GetProperty("stress").GetInt32()));
    }

    // @BR-f09-review-tuan-035: sửa check-in sau khi nộp không đổi bản chụp
    [Fact]
    public async Task BR035_Snapshot_is_frozen()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync<JsonElement>($"/api/client/me/check-ins/{world.Iso(10)}", new { weightKg = 72.4m });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0));
        await world.Student.PutJsonAsync<JsonElement>($"/api/client/me/check-ins/{world.Iso(10)}", new { weightKg = 71.9m });

        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");

        var day = review.GetProperty("report").GetProperty("days").EnumerateArray().Single(d => d.GetProperty("date").GetString() == world.Iso(10));
        Assert.Equal(72.4m, day.GetProperty("weightKg").GetDecimal());
    }

    // NFR-f09-review-tuan-004 @ADR-f09-review-tuan-005: hai lần nộp đầu đồng thời → một review
    [Fact]
    public async Task NFR004_Concurrent_first_submissions_create_one_review()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var results = await Task.WhenAll(
            world.Student.PostBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0)),
            world.Student.PostBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0)));

        Assert.Equal([HttpStatusCode.Conflict, HttpStatusCode.OK], results.Select(r => r.StatusCode).OrderBy(s => (int)s == 200 ? 1 : 0));
        var conflict = results.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("review.stale", (await ErrorOf(conflict)).Code);
        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");
        Assert.Equal(1, review.GetProperty("latestNumber").GetInt32());
    }

    // @BR-f09-review-tuan-019: nháp không vào hàng chờ coach
    [Fact]
    public async Task BR019_Draft_is_not_pending_for_coach()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/draft", new { stress = 4, note = "Vai trái hơi mỏi", videos = Array.Empty<object>() });

        var dashboard = await world.Coach.GetJsonAsync<JsonElement>("/api/admin/dashboard?group=review");

        Assert.DoesNotContain(dashboard.GetProperty("rows").EnumerateArray(), r => r.GetProperty("studentId").GetGuid() == world.StudentId);
    }

    // @BR-f09-review-tuan-017 @ADR-f09-review-tuan-005: hai lần lưu nháp đầu đồng thời không trả 500
    [Fact]
    public async Task ADR005_Concurrent_first_drafts_both_succeed()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var body = new { note = "A", videos = Array.Empty<object>() };

        var results = await Task.WhenAll(
            world.Student.PutBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/draft", body),
            world.Student.PutBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/draft", body));

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    // @BR-f09-review-tuan-010: stress thập phân → 400 review.stress_invalid (không phải lỗi bind chung)
    [Theory]
    [InlineData("draft")]
    [InlineData("submissions")]
    public async Task BR010_Fractional_stress_is_stress_invalid(string action)
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var url = $"/api/client/me/reviews/{world.PhaseId}/2/{action}";
        var body = new { basedOn = 0, stress = 4.5m, videos = Array.Empty<object>() };

        var response = action == "draft" ? await world.Student.PutBodyAsync(url, body) : await world.Student.PostBodyAsync(url, body);

        Assert.Equal((HttpStatusCode.BadRequest, "review.stress_invalid"), await ErrorOf(response));
    }

    // @BR-f09-review-tuan-012: video thiếu link → 400 review.link_invalid (không phải 500)
    [Fact]
    public async Task BR012_Video_without_url_is_link_invalid()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");
        var exerciseId = review.GetProperty("exercises").EnumerateArray().First().GetProperty("exerciseId").GetGuid();

        var response = await world.Student.PostBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/submissions",
            new { basedOn = 0, stress = 4, videos = new[] { new { exerciseId, url = (string?)null } } });

        Assert.Equal((HttpStatusCode.BadRequest, "review.link_invalid"), await ErrorOf(response));
    }

    // @BR-f09-review-tuan-016: lưu nháp trước ngày cuối tuần bị từ chối như nộp (BR-f09-review-tuan-004)
    [Fact]
    public async Task BR016_Draft_before_week_last_day_is_rejected()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var response = await world.Student.PutBodyAsync($"/api/client/me/reviews/{world.PhaseId}/3/draft", new { note = "Sớm", videos = Array.Empty<object>() });

        Assert.Equal((HttpStatusCode.Conflict, "review.week_not_ended"), await ErrorOf(response));
    }

    // @BR-f09-review-tuan-021: nộp lại dựa trên bản cũ → 409 review.stale; GET của học viên không đổi trạng thái (không MarkViewed)
    [Fact]
    public async Task NFR004_Resubmit_based_on_old_number_is_stale_and_get_keeps_status()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0));
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(1, 5));

        var stale = await world.Student.PostBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(1));
        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");

        Assert.Equal((HttpStatusCode.Conflict, "review.stale"), await ErrorOf(stale));
        Assert.Equal(("Submitted", 2), (review.GetProperty("status").GetString(), review.GetProperty("latestNumber").GetInt32()));
    }
}
