using System.Net;
using System.Text.Json;
using static Coaching.Api.IntegrationTests.Reviews.ReviewHttp;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewResponseApiTests(ApiFactory factory)
{
    // NFR-f09-review-tuan-005 @ADR-f09-review-tuan-013: phản hồi + yêu cầu bổ sung ghi audit (người + thời điểm + bản được xử lý) trên đúng review
    [Fact]
    public async Task NFR005_Respond_and_more_info_are_audited()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        var url = $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2";
        var before = ReviewTestWorld.Now(factory);

        await world.Coach.PostJsonAsync<JsonElement>(url + "/more-info", new { number = 1, items = new[] { "Cấp quyền xem video form" } });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });
        var responded = await world.Coach.PostJsonAsync<JsonElement>(url + "/response", new { number = 2, weekComment = "Tuần tốt.", exercises = Array.Empty<object>(), internalNote = "Theo dõi vai trái" });

        Assert.Equal("Responded", responded.GetProperty("status").GetString());
        var audit = await ReviewTestWorld.AuditAsync(factory, "WeeklyReview", await world.ReviewIdAsync(factory, 2));
        var after = ReviewTestWorld.Now(factory);
        Assert.Equal(["review.more_info", "review.responded"], audit.Select(a => a.Action));
        Assert.All(audit, a => Assert.Equal(world.CoachUserId, a.ActorUserId));
        Assert.All(audit, a => Assert.InRange(a.OccurredAt, before, after));
        Assert.Equal([1, 2], audit.Select(a => Details(a.Details).GetProperty("number").GetInt32()));
        Assert.All(audit, a => Assert.Equal((world.PhaseId, 2),
            (Details(a.Details).GetProperty("phaseId").GetGuid(), Details(a.Details).GetProperty("week").GetInt32())));
    }

    // NFR-f09-review-tuan-004: phản hồi bản cũ → 409 review.stale, review giữ Đã nộp
    [Fact]
    public async Task NFR004_Respond_on_old_version_conflicts()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });
        var url = $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2";

        var response = await world.Coach.PostBodyAsync(url + "/response", new { number = 1, weekComment = "Tuần tốt.", exercises = Array.Empty<object>() });

        Assert.Equal((HttpStatusCode.Conflict, "review.stale"), await ErrorOf(response));
        var review = await world.Coach.GetJsonAsync<JsonElement>(url);
        Assert.Equal(("Submitted", 2), (review.GetProperty("status").GetString(), review.GetProperty("latestNumber").GetInt32()));
    }

    private static JsonElement Details(string? json) => JsonDocument.Parse(json!).RootElement;
}
