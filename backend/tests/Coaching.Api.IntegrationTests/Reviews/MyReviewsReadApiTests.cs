using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Reviews;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class MyReviewsReadApiTests(ApiFactory factory)
{
    // @BR-f09-review-tuan-024 @BR-f09-review-tuan-025: tuần đã tới ngày cuối, mới nhất trước, Chưa nộp
    [Fact]
    public async Task BR024_List_has_ended_weeks_newest_first()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var list = await world.Student.GetJsonAsync<JsonElement>("/api/client/me/reviews");

        var weeks = list.GetProperty("weeks").EnumerateArray().ToList();
        Assert.Equal([2, 1], weeks.Select(w => w.GetProperty("week").GetInt32()));
        Assert.Equal("NotSubmitted", weeks[0].GetProperty("status").GetString());
        Assert.Equal(DateTimeOffset.Parse($"{world.Iso(13)}T23:59:59+07:00", CultureInfo.InvariantCulture), weeks[0].GetProperty("deadline").GetDateTimeOffset());
    }

    // @BR-f09-review-tuan-038: tuần chưa nộp → số liệu tính theo dữ liệu hiện tại
    [Fact]
    public async Task BR038_Unsubmitted_week_shows_live_report()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync($"/api/client/me/check-ins/{world.Iso(12)}", new { weightKg = 72.6m });
        await world.Student.PutJsonAsync($"/api/client/me/check-ins/{world.Iso(13)}", new { weightKg = 72.2m });

        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");

        var weight = review.GetProperty("report").GetProperty("metrics").EnumerateArray().Single(m => m.GetProperty("metric").GetString() == "Weight");
        Assert.Equal((72.4m, 2, 7), (weight.GetProperty("average").GetDecimal(), weight.GetProperty("days").GetInt32(), weight.GetProperty("dayCount").GetInt32()));
    }

    // NFR-f09-review-tuan-001: phase của học viên khác coi như không tồn tại
    [Fact]
    public async Task NFR001_Other_students_phase_is_not_found()
    {
        var a = await ReviewTestWorld.CreateAsync(factory);
        var b = await ReviewTestWorld.CreateAsync(factory);

        var response = await a.Student.GetAsync($"/api/client/me/reviews/{b.PhaseId}/2");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // @BR-f09-review-tuan-026: phản hồi đã gửi có trong danh sách + review của học viên, ghi chú nội bộ thì không (NFR-f09-review-tuan-002)
    [Fact]
    public async Task BR026_Responded_feedback_is_shown_without_internal_note()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await SeedReviewAsync(world, 1, (review, exercises, at) =>
            review.Respond(1, new ReviewFeedback("Cân giảm đúng nhịp.", [(exercises[0].ExerciseId, "Lên 26 kg.")], "Theo dõi vai trái"), exercises,
                world.CoachUserId, at));

        var listResponse = await world.Student.GetAsync("/api/client/me/reviews");
        var reviewResponse = await world.Student.GetAsync($"/api/client/me/reviews/{world.PhaseId}/1");

        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var feedback = Assert.Single(list.GetProperty("feedback").EnumerateArray().ToList());
        Assert.Equal((1, "Cân giảm đúng nhịp.", "Lên 26 kg."), (feedback.GetProperty("week").GetInt32(), feedback.GetProperty("weekComment").GetString(),
            feedback.GetProperty("exercises")[0].GetProperty("comment").GetString()));
        var review = await reviewResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Responded", review.GetProperty("status").GetString());
        Assert.Equal("Cân giảm đúng nhịp.", review.GetProperty("feedback").GetProperty("weekComment").GetString());
        Assert.False(review.GetProperty("canEdit").GetBoolean());
        Assert.Equal("review.already_responded", review.GetProperty("blockedCode").GetString());
        Assert.DoesNotContain("Theo dõi vai trái", await listResponse.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("Theo dõi vai trái", await reviewResponse.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    // @BR-f09-review-tuan-027: review cần bổ sung → học viên thấy các mục coach yêu cầu
    [Fact]
    public async Task BR027_More_info_items_are_shown()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await SeedReviewAsync(world, 2, (review, _, at) => review.RequestMoreInfo(1, ["Cấp quyền xem video form"], world.CoachUserId, at));

        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");

        Assert.Equal("NeedsMoreInfo", review.GetProperty("status").GetString());
        Assert.Equal(["Cấp quyền xem video form"], review.GetProperty("moreInfo").GetProperty("items").EnumerateArray().Select(i => i.GetString()));
        Assert.Equal(JsonValueKind.Null, review.GetProperty("feedback").ValueKind);
        Assert.True(review.GetProperty("canEdit").GetBoolean());
    }

    // @BR-f09-review-tuan-026: danh sách chỉ có ngày coach phản hồi khi review Đã phản hồi — yêu cầu bổ sung và bản nộp lại không có
    [Fact]
    public async Task BR026_List_responded_at_only_when_responded()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await SeedReviewAsync(world, 1, (review, _, at) => review.RequestMoreInfo(1, ["Cấp quyền xem video form"], world.CoachUserId, at));
        await SeedReviewAsync(world, 2, (review, exercises, at) =>
            review.Respond(1, new ReviewFeedback("Cân giảm đúng nhịp.", [], null), exercises, world.CoachUserId, at));

        var weeks = await WeeksAsync(world);
        Assert.Equal(("NeedsMoreInfo", JsonValueKind.Null), (weeks[1].GetProperty("status").GetString(), weeks[1].GetProperty("respondedAt").ValueKind));
        Assert.Equal(("Responded", JsonValueKind.String), (weeks[2].GetProperty("status").GetString(), weeks[2].GetProperty("respondedAt").ValueKind));

        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/1/submissions", new { basedOn = 1, stress = 4, videos = Array.Empty<object>() });

        weeks = await WeeksAsync(world);
        Assert.Equal(("Submitted", JsonValueKind.Null), (weeks[1].GetProperty("status").GetString(), weeks[1].GetProperty("respondedAt").ValueKind));
    }

    private static async Task<Dictionary<int, JsonElement>> WeeksAsync(ReviewTestWorld world) =>
        (await world.Student.GetJsonAsync<JsonElement>("/api/client/me/reviews")).GetProperty("weeks").EnumerateArray()
            .ToDictionary(w => w.GetProperty("week").GetInt32());

    /// <summary>Review tuần đã nộp (stress 4, bản chụp thật) rồi coach xử lý bằng Domain — API coach có ở Task 11–12.</summary>
    private async Task SeedReviewAsync(ReviewTestWorld world, int week, Action<WeeklyReview, IReadOnlyList<WeekExercise>, DateTimeOffset> handle)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        var student = await db.Students.SingleAsync(s => s.Id == world.StudentId);
        var phase = (await sp.GetRequiredService<IPhaseRepository>().GetAsync(world.PhaseId, student.CoachId))!;
        var loader = sp.GetRequiredService<ReviewWeekLoader>();
        var data = (await loader.LoadAsync(student.Id, phase, week, clock.Today))!;
        var review = WeeklyReview.Submit(student.Id, phase.Id, week, student.EffectiveReviewDeadline.DeadlineFor(data.Week.LastDay),
            ReviewContent.Create(4, null, null, [], data.Exercises), sp.GetRequiredService<IReviewSnapshotSerializer>().Serialize(loader.Report(data, 4)),
            clock.UtcNow.AddMinutes(-2));
        handle(review, data.Exercises, clock.UtcNow.AddMinutes(-1));
        db.WeeklyReviews.Add(review);
        await db.SaveChangesAsync();
    }

    // NFR-f09-review-tuan-001: coach không gọi được route học viên
    [Fact]
    public async Task NFR001_Coach_cannot_call_client_reviews()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await world.Coach.GetAsync("/api/client/me/reviews")).StatusCode);
    }
}
