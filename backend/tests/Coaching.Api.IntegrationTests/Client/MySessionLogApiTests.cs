using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Client;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

[Collection(ApiCollection.Name)]
public sealed class MySessionLogApiTests(ApiFactory factory)
{
    private DateOnly Today => Plans.PhaseLifecycleRequests.Today(factory);

    // @ADR-f12-nhat-ky-checkin-004: phase Đang chạy có buổi hôm nay → xem trước buổi chưa ghi
    [Fact]
    public async Task ADR004_TodayPreview_200()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var response = await client.GetAsync(TrackingRequests.SessionLogUrl(Today));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = (await response.Content.ReadFromJsonAsync<MySessionLogDto>(JsonSerializerOptions.Web))!;
        Assert.Equal(("NotStarted", true, "Full body"), (log.Status, log.CanEdit, log.SessionName));
        Assert.NotEmpty(log.Exercises);
        Assert.Equal(new MyLogProgressDto(0, log.Exercises.Count), log.Progress);
    }

    // NFR-f12-nhat-ky-checkin-001: học viên B ghi nhật ký hôm nay; học viên A (không có phase) gọi cùng ngày → 404 và không thấy set của B
    [Fact]
    public async Task NFR001_OtherStudentsLog_NotVisible()
    {
        var admin = await factory.AdminClientAsync();
        var (_, studentB) = await ClientRequests.StudentAsync(factory);
        var phaseB = await ClientRequests.RunningTodayAsync(factory, admin, studentB, "Phase của B");
        await TrackingRequests.StartTodayLogAsync(factory, studentB, phaseB.Id, 77.5m, 9);
        var (clientA, _) = await ClientRequests.StudentAsync(factory);

        var response = await clientA.GetAsync(TrackingRequests.SessionLogUrl(Today));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("training_log.no_session", body);
        Assert.DoesNotContain("77.5", body);
        Assert.DoesNotContain("Phase của B", ClientRequests.Strings(body));
    }

    // NFR-f12-nhat-ky-checkin-001: tài khoản coach không dùng được API học viên
    [Fact]
    public async Task NFR001_Coach_Forbidden()
    {
        var admin = await factory.AdminClientAsync();

        var response = await admin.GetAsync(TrackingRequests.SessionLogUrl(Today));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // NFR-f12-nhat-ky-checkin-002 @ADR-f12-nhat-ky-checkin-008: ghi chú hồ sơ, lý do / người sửa phiên bản không có trong nhật ký
    [Fact]
    public async Task NFR002_NoInternalNotes()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Giai đoạn tăng cơ");
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, coachUserId, now) =>
            p.CreateVersion(p.CaptureContent() with { Goal = "Mục tiêu bản 2" }, today.AddDays(1), "Học viên kêu đau vai", today, coachUserId, now));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Students] SET [InternalNote] = {"Hay bỏ buổi chân"} WHERE [Id] = {studentId}");
        }

        var response = await client.GetAsync(TrackingRequests.SessionLogUrl(Today));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var strings = ClientRequests.Strings(await response.Content.ReadAsStringAsync());
        Assert.Contains("Full body", strings); // đối chứng: chuỗi tiếng Việt đọc được sau khi giải mã
        foreach (var hidden in new[] { "Hay bỏ buổi chân", "Học viên kêu đau vai" })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "internalNote" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }
}
