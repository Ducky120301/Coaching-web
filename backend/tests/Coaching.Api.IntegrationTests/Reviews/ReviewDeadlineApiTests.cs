using System.Globalization;
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using static Coaching.Api.IntegrationTests.Reviews.ReviewHttp;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewDeadlineApiTests(ApiFactory factory)
{
    private static string Url(ReviewTestWorld world) => $"/api/admin/students/{world.StudentId}/review-deadline";

    private static async Task<string> VersionAsync(ReviewTestWorld world) =>
        (await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}")).GetProperty("version").GetString()!;

    // @ADR-f09-review-tuan-010 @BR-f09-review-tuan-006 NFR-f09-review-tuan-005: hạn riêng đổi hạn tuần chưa nộp; đặt và bỏ đều ghi audit (người, lúc, chi tiết)
    [Fact]
    public async Task ADR010_Set_and_clear_deadline()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var version = await VersionAsync(world);
        var before = ReviewTestWorld.Now(factory);

        var set = await world.Coach.PutJsonAsync<JsonElement>(Url(world), new { offsetDays = 1, time = "23:59", version });
        Assert.Equal((1, "23:59"), (set.GetProperty("reviewDeadline").GetProperty("offsetDays").GetInt32(), set.GetProperty("reviewDeadline").GetProperty("time").GetString()));
        var week = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");
        Assert.Equal(DateTimeOffset.Parse($"{world.Iso(14)}T23:59:59+07:00", CultureInfo.InvariantCulture), week.GetProperty("deadline").GetDateTimeOffset());

        var cleared = await world.Coach.DeleteJsonAsync<JsonElement>($"{Url(world)}?version={Uri.EscapeDataString(set.GetProperty("version").GetString()!)}");
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("reviewDeadline").ValueKind);

        var audit = await ReviewTestWorld.AuditAsync(factory, "Student", world.StudentId);
        Assert.Equal(2, audit.Count);
        Assert.All(audit, a => Assert.Equal(("student.review_deadline", (Guid?)world.CoachUserId), (a.Action, a.ActorUserId)));
        var after = ReviewTestWorld.Now(factory);
        Assert.All(audit, a => Assert.InRange(a.OccurredAt, before, after));
        using var details = JsonDocument.Parse(audit[0].Details!);
        Assert.Equal((1, "23:59"), (details.RootElement.GetProperty("offsetDays").GetInt32(), details.RootElement.GetProperty("time").GetString()));
        Assert.Null(audit[1].Details);
    }

    // @BR-f09-review-tuan-055 @ADR-f09-review-tuan-010 (API): 7 ngày → 400 review.deadline_invalid
    [Fact]
    public async Task BR055_Offset_7_is_bad_request()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var response = await world.Coach.PutBodyAsync(Url(world), new { offsetDays = 7, time = "23:59", version = await VersionAsync(world) });

        Assert.Equal((HttpStatusCode.BadRequest, "review.deadline_invalid"), await ErrorOf(response));
    }

    // @ADR-f09-review-tuan-010: giờ sai định dạng HH:mm → 400 review.deadline_invalid
    [Theory]
    [InlineData("25:00")]
    [InlineData("9h30")]
    public async Task ADR010_Bad_time_format_is_bad_request(string time)
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var response = await world.Coach.PutBodyAsync(Url(world), new { offsetDays = 1, time, version = await VersionAsync(world) });

        Assert.Equal((HttpStatusCode.BadRequest, "review.deadline_invalid"), await ErrorOf(response));
    }

    // @ADR-f09-review-tuan-010: rowversion hồ sơ như F02 — thiếu version → 400, version cũ → 409 (đặt và bỏ)
    [Fact]
    public async Task ADR010_Missing_or_stale_version_is_rejected()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var old = await VersionAsync(world);
        await world.Coach.PutJsonAsync<JsonElement>(Url(world), new { offsetDays = 1, time = "23:59", version = old });

        Assert.Equal((HttpStatusCode.BadRequest, "student.version_required"),
            await ErrorOf(await world.Coach.PutBodyAsync(Url(world), new { offsetDays = 2, time = "20:00" })));
        Assert.Equal((HttpStatusCode.BadRequest, "student.version_required"), await ErrorOf(await world.Coach.DeleteAsync(Url(world))));
        Assert.Equal((HttpStatusCode.Conflict, "student.version_conflict"),
            await ErrorOf(await world.Coach.PutBodyAsync(Url(world), new { offsetDays = 2, time = "20:00", version = old })));
        Assert.Equal((HttpStatusCode.Conflict, "student.version_conflict"),
            await ErrorOf(await world.Coach.DeleteAsync($"{Url(world)}?version={Uri.EscapeDataString(old)}")));
    }

    // NFR-f09-review-tuan-001 @ADR-f09-review-tuan-010: coach không phụ trách học viên → 404 student.not_found, hạn không đổi
    [Fact]
    public async Task NFR001_Other_coach_cannot_change_deadline()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var version = await VersionAsync(world);
        var other = await PhaseChangeRequests.OtherCoachClientAsync(factory);

        Assert.Equal((HttpStatusCode.NotFound, "student.not_found"),
            await ErrorOf(await other.PutBodyAsync(Url(world), new { offsetDays = 1, time = "23:59", version })));
        Assert.Equal((HttpStatusCode.NotFound, "student.not_found"),
            await ErrorOf(await other.DeleteAsync($"{Url(world)}?version={Uri.EscapeDataString(version)}")));

        var detail = await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}");
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("reviewDeadline").ValueKind);
        Assert.Empty(await ReviewTestWorld.AuditAsync(factory, "Student", world.StudentId));
    }
}
