using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class StudentReviewsApiTests(ApiFactory factory)
{
    private static object Submit(int basedOn) => new { basedOn, stress = 4, photoUrl = "https://drive.google.com/drive/folders/1aX", videos = Array.Empty<object>() };

    private static async Task<ReviewWorld> SubmittedAsync(ApiFactory factory)
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0));
        return new ReviewWorld(world, $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2");
    }

    private sealed record ReviewWorld(ReviewTestWorld World, string Url);

    private static async Task<(HttpStatusCode Status, string? Code)> ErrorOf(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body.TryGetProperty("code", out var code) ? code.GetString() : null);
    }

    // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: GET không đổi trạng thái; POST viewed đổi
    [Fact]
    public async Task ADR006_Get_is_side_effect_free_viewed_marks()
    {
        var r = await SubmittedAsync(factory);
        Assert.Equal("Submitted", (await r.World.Coach.GetJsonAsync<JsonElement>(r.Url)).GetProperty("status").GetString());
        Assert.Equal("Submitted", (await r.World.Coach.GetJsonAsync<JsonElement>(r.Url)).GetProperty("status").GetString());

        var viewed = await r.World.Coach.PostJsonAsync<JsonElement>(r.Url + "/viewed", new { number = 1 });

        Assert.Equal("Viewed", viewed.GetProperty("status").GetString());
    }

    // @BR-f09-review-tuan-054: coach không sửa được số liệu học viên — không có route ghi nhật ký/check-in phía admin, route học viên → 403
    [Fact]
    public async Task BR054_Coach_cannot_edit_student_data()
    {
        var r = await SubmittedAsync(factory);
        var put = await r.World.Coach.PutBodyAsync($"/api/client/me/check-ins/{r.World.Iso(10)}", new { weightKg = 70m });
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        var adminRoutes = ReviewTestWorld.AdminRouteTemplates(factory);
        Assert.DoesNotContain(adminRoutes, t => t.Contains("check-ins", StringComparison.OrdinalIgnoreCase) || t.Contains("session-logs", StringComparison.OrdinalIgnoreCase));
    }

    // NFR-f09-review-tuan-004: đánh dấu link bản cũ → 409
    [Fact]
    public async Task NFR004_Mark_link_on_old_version_conflicts()
    {
        var r = await SubmittedAsync(factory);
        await r.World.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{r.World.PhaseId}/2/submissions", Submit(1));

        var response = await r.World.Coach.PutBodyAsync(r.Url + "/links", new { number = 1, key = "photo", mark = "Ok" });

        Assert.Equal((HttpStatusCode.Conflict, "review.stale"), await ErrorOf(response));
    }

    // @BR-f09-review-tuan-052: dấu link chỉ là Ok / NoAccess — dấu khác, thiếu bản hay thiếu khoá → 400 review.mark_invalid
    [Fact]
    public async Task BR052_Invalid_mark_is_rejected()
    {
        var r = await SubmittedAsync(factory);

        foreach (var body in new object[]
                 {
                     new { number = 1, key = "photo", mark = "Unchecked" },
                     new { number = 1, key = "photo", mark = "Maybe" },
                     new { number = 1, key = "photo" },
                     new { key = "photo", mark = "Ok" },
                     new { number = 1, mark = "Ok" },
                 })
            Assert.Equal((HttpStatusCode.BadRequest, "review.mark_invalid"), await ErrorOf(await r.World.Coach.PutBodyAsync(r.Url + "/links", body)));

        var marked = await r.World.Coach.PutJsonAsync<JsonElement>(r.Url + "/links", new { number = 1, key = "photo", mark = "NoAccess" });
        var photo = marked.GetProperty("links").EnumerateArray().Single(l => l.GetProperty("key").GetString() == "photo");
        Assert.Equal("NoAccess", photo.GetProperty("mark").GetString());
    }

    // NFR-f09-review-tuan-001: học viên gọi route admin → 403
    [Fact]
    public async Task NFR001_Student_cannot_call_admin_reviews()
    {
        var r = await SubmittedAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await r.World.Student.GetAsync(r.Url)).StatusCode);
    }

    // NFR-f09-review-tuan-001: coach không phụ trách học viên → 404 student.not_found, không đổi trạng thái
    [Fact]
    public async Task NFR001_Other_coach_sees_no_review()
    {
        var r = await SubmittedAsync(factory);
        var other = await PhaseChangeRequests.OtherCoachClientAsync(factory);

        Assert.Equal((HttpStatusCode.NotFound, "student.not_found"), await ErrorOf(await other.GetAsync($"/api/admin/students/{r.World.StudentId}/reviews")));
        Assert.Equal((HttpStatusCode.NotFound, "student.not_found"), await ErrorOf(await other.GetAsync(r.Url)));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostBodyAsync(r.Url + "/viewed", new { number = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutBodyAsync(r.Url + "/links", new { number = 1, key = "photo", mark = "Ok" })).StatusCode);

        var review = await r.World.Coach.GetJsonAsync<JsonElement>(r.Url);
        Assert.Equal("Submitted", review.GetProperty("status").GetString());
        Assert.Equal("Unchecked", review.GetProperty("links")[0].GetProperty("mark").GetString());
    }

    // Lỗi staging 2026-12-15 (tech-design F09, UI Admin-Review): dòng phụ "Phase {n}: {tên}, tuần …" — n = số thứ tự phase theo ngày bắt đầu,
    // không tính phase Nháp (như trang Tiến độ, @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-003)
    [Fact]
    public async Task Review_has_phase_number_counting_published_phases_by_start()
    {
        var r = await SubmittedAsync(factory);
        await PhaseLifecycleRequests.PublishableDraftAsync(r.World.Coach, r.World.StudentId, r.World.Start.AddDays(-28), weeks: 4, name: "Nháp cũ");

        var review = await r.World.Coach.GetJsonAsync<JsonElement>(r.Url);

        Assert.Equal("Phase 2", review.GetProperty("phaseName").GetString());
        Assert.Equal(1, review.GetProperty("phaseNumber").GetInt32());
    }

    // Change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te (AD06): phase kết thúc sớm → "tuần n/{số tuần}" theo số tuần thực tế đã chạy,
    // không theo số tuần dự kiến (phase 4 tuần bắt đầu hôm nay − 13, kết thúc hôm nay → 2 tuần)
    [Fact]
    public async Task Review_of_an_early_ended_phase_counts_the_weeks_actually_run()
    {
        var r = await SubmittedAsync(factory);
        var phase = await PhaseRequests.GetAsync(r.World.Coach, r.World.PhaseId);
        var ended = await r.World.Coach.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end",
            new { version = phase.Version, nextStart = (string?)null, reason = (string?)null, conclusion = "Hoàn thành phase" });
        Assert.True(ended.IsSuccessStatusCode, await ended.Content.ReadAsStringAsync());

        var review = await r.World.Coach.GetJsonAsync<JsonElement>(r.Url);

        Assert.Equal((2, 2), (review.GetProperty("week").GetInt32(), review.GetProperty("weekCount").GetInt32()));
    }

    // @BR-f09-review-tuan-039: danh sách review của học viên theo tuần, mới nhất trước; tuần chưa nộp = NotSubmitted
    [Fact]
    public async Task BR039_List_has_weeks_with_status()
    {
        var r = await SubmittedAsync(factory);

        var weeks = await r.World.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{r.World.StudentId}/reviews");

        var rows = weeks.EnumerateArray().Select(w => (w.GetProperty("week").GetInt32(), w.GetProperty("status").GetString())).ToList();
        Assert.Equal((2, "Submitted"), rows.Single(x => x.Item1 == 2));
        Assert.Equal((1, "NotSubmitted"), rows.Single(x => x.Item1 == 1));
        Assert.Equal(rows.Select(x => x.Item1).OrderByDescending(n => n), rows.Select(x => x.Item1));
    }

    // NFR-f09-review-tuan-002: JSON học viên không chứa ghi chú nội bộ / dấu link (sau khi coach đánh dấu)
    [Fact]
    public async Task NFR002_Client_json_has_no_mark()
    {
        var r = await SubmittedAsync(factory);
        await r.World.Coach.PutJsonAsync<JsonElement>(r.Url + "/links", new { number = 1, key = "photo", mark = "NoAccess" });

        var json = await r.World.Student.GetStringAsync($"/api/client/me/reviews/{r.World.PhaseId}/2");

        Assert.DoesNotContain("NoAccess", json, StringComparison.Ordinal);
        Assert.DoesNotContain("mark", json, StringComparison.OrdinalIgnoreCase);
    }
}
