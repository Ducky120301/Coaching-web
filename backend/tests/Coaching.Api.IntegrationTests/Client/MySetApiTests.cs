using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Client;
using Coaching.Application.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F12 Task 7 — PUT / DELETE một set (@ADR-f12-nhat-ky-checkin-002 @ADR-f12-nhat-ky-checkin-003).</summary>
[Collection(ApiCollection.Name)]
public sealed class MySetApiTests(ApiFactory factory)
{
    private DateOnly Today => Plans.PhaseLifecycleRequests.Today(factory);

    private Task<HttpResponseMessage> PutAsync(HttpClient client, int number, decimal? kg, int reps, int slot = 1) =>
        client.PutAsJsonAsync(TrackingRequests.SetUrl(Today, slot, number), new { kg, reps });

    private async Task<(int Logs, int Sets)> CountAsync(Guid studentId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = Today;
        var logs = await db.SessionLogs.CountAsync(l => l.StudentId == studentId && l.Date == today);
        var sets = (await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM [SetLogs] s JOIN [SessionLogs] l ON l.[Id] = s.[SessionLogId]
            WHERE l.[StudentId] = {studentId} AND l.[Date] = {today}
            """).ToListAsync()).Single();
        return (logs, sets);
    }

    // NFR-f12-nhat-ky-checkin-004: hai thiết bị cùng ghi set đầu tiên (set khác nhau) của ngày chưa có nhật ký → một nhật ký, đủ hai set
    [Fact]
    public async Task NFR004_ConcurrentFirstSets_OneLogBothSets()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var responses = await Task.WhenAll(PutAsync(client, 1, 26m, 10), PutAsync(client, 2, 26m, 9));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal((1, 2), await CountAsync(studentId));
    }

    // NFR-f12-nhat-ky-checkin-004: hai lần lưu cùng một set → một dòng, reps là của một trong hai lần
    [Fact]
    public async Task NFR004_ConcurrentSameSet_OneRow()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var responses = await Task.WhenAll(PutAsync(client, 3, 26m, 9), PutAsync(client, 3, 26m, 8));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal((1, 1), await CountAsync(studentId));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reps = (await db.Database.SqlQuery<int>($"""
            SELECT s.[Reps] AS [Value] FROM [SetLogs] s JOIN [SessionLogs] l ON l.[Id] = s.[SessionLogId] WHERE l.[StudentId] = {studentId}
            """).ToListAsync()).Single();
        Assert.Contains(reps, new[] { 8, 9 });
    }

    // NFR-f12-nhat-ky-checkin-001: học viên A không có phase ghi set cho ngày chỉ B có buổi → 404, B không có nhật ký mới
    [Fact]
    public async Task NFR001_OtherStudentsPhase_NotFound()
    {
        var admin = await factory.AdminClientAsync();
        var (_, studentB) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentB, "Phase của B");
        var (clientA, studentA) = await ClientRequests.StudentAsync(factory);

        var response = await PutAsync(clientA, 1, 26m, 9);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("training_log.no_session", await response.Content.ReadAsStringAsync());
        Assert.Equal((0, 0), await CountAsync(studentB));
        Assert.Equal((0, 0), await CountAsync(studentA));
    }

    // @BR-f12-nhat-ky-checkin-038: sửa kg set đã ghi → volume bài coach thấy ở tiến độ phase (F08) tính lại
    [Fact]
    public async Task BR038_EditPastSet_CoachProgressRecalculated()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        await TrackingRequests.StartTodayLogAsync(factory, studentId, phase.Id, 26m, 10);

        var edit = await PutAsync(client, 1, 28m, 10);

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(280m, (await edit.Content.ReadFromJsonAsync<MySessionLogSummaryDto>())!.ExerciseVolume);
        var progress = await admin.GetAsync($"/api/admin/students/{studentId}/phases/{phase.Id}/progress");
        Assert.Equal(HttpStatusCode.OK, progress.StatusCode);
        var dto = (await progress.Content.ReadFromJsonAsync<PhaseProgressDto>())!;
        Assert.Equal(280m, dto.Weeks.SelectMany(w => w.Volume).Sum(v => v.Kg));
    }

    // @BR-f12-nhat-ky-checkin-013: xoá set → 200, số bài đã ghi giảm
    [Fact]
    public async Task BR013_DeleteSet_200_ProgressUpdated()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        await TrackingRequests.StartTodayLogAsync(factory, studentId, phase.Id, 26m, 10);

        var response = await client.DeleteAsync(TrackingRequests.SetUrl(Today, 1, 1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = (await response.Content.ReadFromJsonAsync<MySessionLogSummaryDto>())!;
        Assert.Equal(0, summary.Progress.Logged);
        Assert.Equal((1, 0), await CountAsync(studentId));
    }

    // NFR-f12-nhat-ky-checkin-003: lưu set p95 < 300 ms (smoke — 20 lần liên tiếp trên nhật ký đã có, bỏ lần đầu)
    [Fact]
    public async Task NFR003_SaveSet_Under300ms_Smoke()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(client, 1, 20m, 10)).StatusCode); // tạo nhật ký + làm nóng

        var times = new List<long>();
        for (var i = 0; i < 20; i++)
        {
            var watch = Stopwatch.StartNew();
            var response = await PutAsync(client, 1 + (i % 3), 20m + i, 10);
            watch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            times.Add(watch.ElapsedMilliseconds);
        }

        times.Sort();
        Assert.True(times[18] < 300, $"p95 = {times[18]} ms");
    }
}
