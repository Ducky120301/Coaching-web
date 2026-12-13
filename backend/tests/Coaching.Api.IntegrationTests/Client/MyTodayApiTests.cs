using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Client;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

[Collection(ApiCollection.Name)]
public sealed class MyTodayApiTests(ApiFactory factory)
{
    // @ADR-f11-hom-nay-lich-dinh-duong-007: học viên đọc trang hôm nay của phase Đang chạy của mình
    [Fact]
    public async Task ADR007_Student_reads_today_of_own_running_phase()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Giai đoạn tăng cơ");

        var response = await client.GetAsync(ClientRequests.TodayUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var today = (await response.Content.ReadFromJsonAsync<MyTodayDto>(JsonSerializerOptions.Web))!;
        Assert.Equal(("Giai đoạn tăng cơ", "Running", "Full body"), (today.Phase!.Name, today.Phase.Status, today.Session!.Name));
        Assert.Equal(7, today.Week!.Days.Count);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên khác không thấy phase của học viên này; coach gọi API học viên → 403
    [Fact]
    public async Task NFR001_Other_students_see_nothing_and_coach_is_forbidden()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ownerId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, ownerId, "Phase riêng của A");
        var (other, _) = await ClientRequests.StudentAsync(factory);

        var response = await other.GetAsync(ClientRequests.TodayUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("Phase riêng của A", ClientRequests.Strings(await response.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(ClientRequests.TodayUrl)).StatusCode);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-002 @ADR-f11-hom-nay-lich-dinh-duong-007: ghi chú hồ sơ, lý do và mục tiêu phase tiếp theo, lý do sửa / người sửa phiên
    // bản, nội dung bản đã huỷ không bao giờ có trong dữ liệu trả cho học viên
    [Fact]
    public async Task NFR002_Today_never_contains_coach_internal_notes()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Giai đoạn tăng cơ");
        Guid pendingId = default;
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, coachUserId, now) =>
            pendingId = p.CreateVersion(p.CaptureContent() with { Goal = "Bản đã huỷ" }, today.AddDays(1), "Đổi ý", today, coachUserId, now).Id);
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, _, now) => p.CancelPendingVersion(pendingId, today, now));
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, coachUserId, now) =>
            p.CreateVersion(p.CaptureContent() with { Goal = "Mục tiêu bản 2" }, today.AddDays(1), "Học viên than đói", today, coachUserId, now));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Students] SET [InternalNote] = {"Hay bỏ buổi chân"} WHERE [Id] = {studentId}");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [NextPhaseNote] = {"Chuyển sang Lean bulk"} WHERE [Id] = {phase.Id}");
        }

        var response = await client.GetAsync(ClientRequests.TodayUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var strings = ClientRequests.Strings(await response.Content.ReadAsStringAsync());
        Assert.Contains("Giai đoạn tăng cơ", strings); // đối chứng: tên phase tiếng Việt có dấu đọc được sau khi giải mã (body gốc escape uXXXX)
        foreach (var hidden in new[] { "Hay bỏ buổi chân", "Chuyển sang Lean bulk", "Học viên than đói", "Bản đã huỷ", "Đổi ý" })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "nextPhaseNote", "internalNote", "originalMeals", "versionNumber" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }
}
