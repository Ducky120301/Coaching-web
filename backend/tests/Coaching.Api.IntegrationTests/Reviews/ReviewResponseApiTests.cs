using System.Net;
using System.Text.Json;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewResponseApiTests(ApiFactory factory)
{
    // NFR-f09-review-tuan-005 @ADR-f09-review-tuan-013: phản hồi + yêu cầu bổ sung ghi audit (người + thời điểm)
    [Fact]
    public async Task NFR005_Respond_and_more_info_are_audited()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        var url = $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2";

        await world.Coach.PostJsonAsync<JsonElement>(url + "/more-info", new { number = 1, items = new[] { "Cấp quyền xem video form" } });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });
        var responded = await world.Coach.PostJsonAsync<JsonElement>(url + "/response", new { number = 2, weekComment = "Tuần tốt.", exercises = Array.Empty<object>(), internalNote = "Theo dõi vai trái" });

        Assert.Equal("Responded", responded.GetProperty("status").GetString());
        var audit = await ReviewTestWorld.AuditAsync(factory, "WeeklyReview");
        Assert.Contains(audit, a => a.Action == "review.more_info" && a.ActorUserId == world.CoachUserId);
        Assert.Contains(audit, a => a.Action == "review.responded" && a.ActorUserId == world.CoachUserId);
    }

    // NFR-f09-review-tuan-004: phản hồi bản cũ → 409, review giữ Đã nộp
    [Fact]
    public async Task NFR004_Respond_on_old_version_conflicts()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });

        var response = await world.Coach.PostBodyAsync($"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2/response",
            new { number = 1, weekComment = "Tuần tốt.", exercises = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
