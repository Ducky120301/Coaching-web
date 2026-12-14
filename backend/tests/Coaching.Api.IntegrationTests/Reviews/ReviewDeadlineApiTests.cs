using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewDeadlineApiTests(ApiFactory factory)
{
    // @ADR-f09-review-tuan-010 @BR-f09-review-tuan-006: hạn riêng đổi hạn tuần chưa nộp; audit
    [Fact]
    public async Task ADR010_Set_and_clear_deadline()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var detail = await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}");
        var version = detail.GetProperty("version").GetString();

        var set = await world.Coach.PutJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}/review-deadline", new { offsetDays = 1, time = "23:59", version });
        Assert.Equal((1, "23:59"), (set.GetProperty("reviewDeadline").GetProperty("offsetDays").GetInt32(), set.GetProperty("reviewDeadline").GetProperty("time").GetString()));
        var week = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");
        Assert.Equal(DateTimeOffset.Parse($"{world.Iso(14)}T23:59:59+07:00", CultureInfo.InvariantCulture), week.GetProperty("deadline").GetDateTimeOffset());

        var cleared = await world.Coach.DeleteJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}/review-deadline?version={Uri.EscapeDataString(set.GetProperty("version").GetString()!)}");
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("reviewDeadline").ValueKind);
        Assert.Contains(await ReviewTestWorld.AuditAsync(factory, "Student"), a => a.Action == "student.review_deadline");
    }

    // @BR-f09-review-tuan-055 (API): 7 ngày → 400
    [Fact]
    public async Task Offset_7_is_bad_request()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var version = (await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}")).GetProperty("version").GetString();

        var response = await world.Coach.PutBodyAsync($"/api/admin/students/{world.StudentId}/review-deadline", new { offsetDays = 7, time = "23:59", version });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
