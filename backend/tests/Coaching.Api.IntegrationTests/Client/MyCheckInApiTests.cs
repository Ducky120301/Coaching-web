using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Client;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F12 Task 9 — GET / PUT /api/client/me/check-ins/{date} (@ADR-f12-nhat-ky-checkin-006).</summary>
[Collection(ApiCollection.Name)]
public sealed class MyCheckInApiTests(ApiFactory factory)
{
    private DateOnly Today => Plans.PhaseLifecycleRequests.Today(factory);

    private async Task<int> CountAsync(Guid studentId, DateOnly date)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.CheckIns.CountAsync(c => c.StudentId == studentId && c.Date == date);
    }

    // NFR-f12-nhat-ky-checkin-001: học viên B check-in → A đọc cùng ngày thấy trống
    [Fact]
    public async Task NFR001_OtherStudentsCheckIn_NotVisible()
    {
        var (clientB, _) = await ClientRequests.StudentAsync(factory);
        var (clientA, _) = await ClientRequests.StudentAsync(factory);
        var put = await clientB.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today), new { weightKg = 77.7m, note = "ghi chú của B" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var response = await clientA.GetAsync(TrackingRequests.CheckInUrl(Today));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<MyCheckInDto>())!;
        Assert.Equal(new MyCheckInValuesDto(null, null, null, null, null, null), dto.Values);
        Assert.Null(dto.Note);
        Assert.DoesNotContain("77.7", await response.Content.ReadAsStringAsync());
    }

    // NFR-f12-nhat-ky-checkin-004: hai PUT song song cùng ngày (chưa có check-in) → cả hai 200, đúng một dòng
    [Fact]
    public async Task NFR004_ConcurrentCreate_OneRow()
    {
        var (client, studentId) = await ClientRequests.StudentAsync(factory);

        var responses = await Task.WhenAll(
            client.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today), new { weightKg = 72.2m }),
            client.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today), new { weightKg = 72.4m, steps = 8000 }));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await CountAsync(studentId, Today));
    }

    // NFR-f12-nhat-ky-checkin-001: tài khoản coach không dùng được API check-in học viên
    [Fact]
    public async Task NFR001_Coach_Forbidden()
    {
        var admin = await factory.AdminClientAsync();

        var get = await admin.GetAsync(TrackingRequests.CheckInUrl(Today));
        var put = await admin.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today), new { weightKg = 72m });

        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
    }

    // @ADR-f12-nhat-ky-checkin-006: điểm tuân thủ 0, số lẻ hoặc số bước lẻ qua API → 400 checkin.value_invalid (không phải request.invalid)
    [Theory]
    [InlineData("""{"trainingAdherence":0}""")]
    [InlineData("""{"trainingAdherence":7.5}""")]
    [InlineData("""{"dietAdherence":256}""")]
    [InlineData("""{"steps":8000.5}""")]
    [InlineData("""{"weightKg":19}""")]
    public async Task ADR006_InvalidValueViaApi_400(string json)
    {
        var (client, studentId) = await ClientRequests.StudentAsync(factory);

        var response = await client.PutAsync(TrackingRequests.CheckInUrl(Today), new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("checkin.value_invalid", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(0, await CountAsync(studentId, Today));
    }

    // @BR-f12-nhat-ky-checkin-029 @ADR-f12-nhat-ky-checkin-006: PUT lần hai thay toàn bộ giá trị, vẫn một dòng
    [Fact]
    public async Task BR029_PutTwice_ReplacesAll_OneRow()
    {
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await client.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today), new { weightKg = 72.2m, sleepHours = 7m });

        var second = await client.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today), new { weightKg = 72.2m });

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var dto = (await second.Content.ReadFromJsonAsync<MyCheckInDto>())!;
        Assert.Equal((72.2m, (decimal?)null), (dto.Values.WeightKg, dto.Values.SleepHours));
        Assert.Equal(1, await CountAsync(studentId, Today));
    }

    // @BR-f12-nhat-ky-checkin-028: ngày tương lai → 400 training_log.future_day
    [Fact]
    public async Task BR028_FutureDay_400()
    {
        var (client, _) = await ClientRequests.StudentAsync(factory);

        var response = await client.PutAsJsonAsync(TrackingRequests.CheckInUrl(Today.AddDays(1)), new { weightKg = 72m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("training_log.future_day", await response.Content.ReadAsStringAsync());
    }
}
