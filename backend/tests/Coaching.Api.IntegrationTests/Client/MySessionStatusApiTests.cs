using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Client;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F12 Task 8 — PUT status và PUT RIR / ghi chú theo bài (@BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024).</summary>
[Collection(ApiCollection.Name)]
public sealed class MySessionStatusApiTests(ApiFactory factory)
{
    private DateOnly Today => Plans.PhaseLifecycleRequests.Today(factory);

    private async Task<MySessionLogDto> GetAsync(HttpClient client)
    {
        var response = await client.GetAsync(TrackingRequests.SessionLogUrl(Today));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MySessionLogDto>(JsonSerializerOptions.Web))!;
    }

    private Task<HttpResponseMessage> StatusAsync(HttpClient client, string status) =>
        client.PutAsJsonAsync(TrackingRequests.StatusUrl(Today), new { status });

    // @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024: Completed → Draft → Skipped; Skipped xoá set + RIR, giữ ghi chú
    [Fact]
    public async Task Completed_Then_Draft_Then_Skipped_RoundTrip()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        await TrackingRequests.StartTodayLogAsync(factory, studentId, phase.Id, 26m, 10);
        var exercise = await client.PutAsJsonAsync(TrackingRequests.ExerciseUrl(Today, 1), new { actualRir = "1", note = "đau gối" });
        Assert.Equal(HttpStatusCode.OK, exercise.StatusCode);

        var completed = await StatusAsync(client, "Completed");
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal("Completed", (await completed.Content.ReadFromJsonAsync<MySessionLogSummaryDto>(JsonSerializerOptions.Web))!.Status);
        Assert.Equal("Completed", (await GetAsync(client)).Status);

        Assert.Equal(HttpStatusCode.OK, (await StatusAsync(client, "Draft")).StatusCode);
        var draft = await GetAsync(client);
        Assert.Equal("Draft", draft.Status);
        Assert.Single(draft.Exercises.Single(e => e.Slot == 1).Sets);

        Assert.Equal(HttpStatusCode.OK, (await StatusAsync(client, "Skipped")).StatusCode);
        var skipped = await GetAsync(client);
        Assert.Equal("Skipped", skipped.Status);
        Assert.All(skipped.Exercises, e => Assert.Empty(e.Sets));
        var first = skipped.Exercises.Single(e => e.Slot == 1);
        Assert.Null(first.ActualRir);
        Assert.Equal("đau gối", first.Note);
    }

    // @BR-f12-nhat-ky-checkin-015 @BR-f12-nhat-ky-checkin-016: PUT exercises/{slot} lưu RIR + ghi chú; mã sai → 400 có mã
    [Fact]
    public async Task SaveExercise_Ok_Then_InvalidRir_400()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        await TrackingRequests.StartTodayLogAsync(factory, studentId, phase.Id, 26m, 10);

        var ok = await client.PutAsJsonAsync(TrackingRequests.ExerciseUrl(Today, 1), new { actualRir = "4+", note = "nhẹ" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var first = (await GetAsync(client)).Exercises.Single(e => e.Slot == 1);
        Assert.Equal(("4+", "nhẹ"), (first.ActualRir, first.Note));

        var bad = await client.PutAsJsonAsync(TrackingRequests.ExerciseUrl(Today, 1), new { actualRir = "5" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("exercise_log.rir_invalid", await bad.Content.ReadAsStringAsync());
    }

    // Validator: trạng thái lạ → 400 session_log.status_invalid
    [Fact]
    public async Task Status_Invalid_400()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var response = await StatusAsync(client, "Done");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("session_log.status_invalid", await response.Content.ReadAsStringAsync());
    }

    // NFR-f12-nhat-ky-checkin-001: tài khoản coach không dùng được PUT status / exercises
    [Fact]
    public async Task Coach_Forbidden()
    {
        var admin = await factory.AdminClientAsync();

        var status = await StatusAsync(admin, "Draft");
        var exercise = await admin.PutAsJsonAsync(TrackingRequests.ExerciseUrl(Today, 1), new { actualRir = "1" });

        Assert.Equal(HttpStatusCode.Forbidden, status.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, exercise.StatusCode);
    }
}
