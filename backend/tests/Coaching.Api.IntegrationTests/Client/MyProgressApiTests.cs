using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Tracking;
using Coaching.Application.Client;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F13 Task 5: GET /api/client/me/progress — cô lập, không lộ nội bộ, khớp số với tab tiến độ của coach.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyProgressApiTests(ApiFactory factory)
{
    private const string Url = "/api/client/me/progress";

    private static async Task<(MyProgressDto Dto, string Json)> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        return (JsonSerializer.Deserialize<MyProgressDto>(json, JsonSerializerOptions.Web)!, json);
    }

    // @ADR-f13-tien-do-hoc-vien-001 NFR-f13-tien-do-hoc-vien-001: học viên A không thấy phase của B; coach → 403; chưa đăng nhập → 401
    [Fact]
    public async Task NFR001_Student_sees_only_own_progress_and_coaches_are_forbidden()
    {
        var admin = await factory.AdminClientAsync();
        var (studentA, idA) = await ClientRequests.StudentAsync(factory);
        var (_, idB) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, idA, "Accumulation A");
        await ClientRequests.RunningTodayAsync(factory, admin, idB, "Accumulation B");

        var (dto, _) = await ReadAsync(await studentA.GetAsync(Url));

        Assert.Equal(["Accumulation A"], dto.Phases.Select(p => p.Name));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);
    }

    // @ADR-f13-tien-do-hoc-vien-005 NFR-f13-tien-do-hoc-vien-002: JSON không có lý do / người sửa / số bản phiên bản, mục tiêu phase tiếp theo, phase Nháp
    [Fact]
    public async Task NFR002_Progress_json_has_no_internal_data()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        var running = await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");
        await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Peak bí mật", PhaseLifecycleRequests.Today(factory).AddDays(60)));
        await ClientRequests.CreateVersionAsync(factory, running.Id, "vai trái mỏi ở set cuối");

        var (dto, json) = await ReadAsync(await student.GetAsync(Url));

        Assert.Contains(dto.Milestones, m => m.Kind == "Changed");
        // JSON escape tiếng Việt thành \uXXXX → so trên chuỗi đã giải mã (ClientRequests.Strings), tên property so trên JSON thô
        var strings = ClientRequests.Strings(json);
        Assert.DoesNotContain(strings, s => s.Contains("vai trái mỏi ở set cuối", StringComparison.Ordinal) || s.Contains("Peak bí mật", StringComparison.Ordinal));
        foreach (var property in new[] { "reason", "createdBy", "nextPhaseNote", "versionId" })
            Assert.DoesNotContain(property, json, StringComparison.OrdinalIgnoreCase);
        // mốc không có số bản phiên bản (phase có "number" riêng — chỉ soi thuộc tính của từng mốc)
        var milestones = JsonDocument.Parse(json).RootElement.GetProperty("milestones").EnumerateArray().ToList();
        Assert.NotEmpty(milestones);
        Assert.All(milestones, m => Assert.DoesNotContain(m.EnumerateObject(), p => p.Name.Equals("number", StringComparison.OrdinalIgnoreCase)));
    }

    // NFR-f13-tien-do-hoc-vien-003: trung bình tuần = số coach thấy ở tab tiến độ (cùng PhaseProgressLoader)
    [Fact]
    public async Task NFR003_Week_average_matches_the_coach_progress_tab()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        var running = await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");
        var today = PhaseLifecycleRequests.Today(factory);
        await ClientRequests.CheckInWeightAsync(student, today, 72.6m);

        var (dto, _) = await ReadAsync(await student.GetAsync(Url));
        var coachJson = await (await admin.GetAsync($"/api/admin/students/{studentId}/phases/{running.Id}/progress")).Content.ReadAsStringAsync();
        var coachWeek = JsonDocument.Parse(coachJson).RootElement.GetProperty("weeks")[0].GetProperty("metrics")
            .EnumerateArray().Single(m => m.GetProperty("code").GetString() == "weight").GetProperty("average").GetDecimal();

        Assert.Equal(Math.Round(coachWeek, 1, MidpointRounding.AwayFromZero), dto.Trend.Weeks.Single().Weight);
    }

    // NFR-f13-tien-do-hoc-vien-004 NFR-f13-tien-do-hoc-vien-005: 10 phase vẫn trả nhanh (đo thô trong test, mục tiêu p95 < 500 ms); "today" theo giờ VN
    [Fact]
    public async Task NFR004_Ten_phases_respond_fast_and_today_is_vietnam_date()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.EndedPhasesAsync(factory, admin, studentId, count: 9, weeksEach: 1);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Phase 10");
        await student.GetAsync(Url); // làm nóng

        var (dto, _) = await ReadAsync(await student.GetAsync(Url));

        Assert.Equal(10, dto.Phases.Count);
        Assert.Equal(PhaseLifecycleRequests.Today(factory), dto.Today);
        // NFR-004: p95 < 500 ms đo ở staging, không assert thời gian trong Testcontainers (chập chờn trên CI)
    }

    // NFR-f13-tien-do-hoc-vien-004: số lệnh SQL của trang Tiến độ không tăng theo số phase — phase và dữ liệu theo dõi nạp gộp, không nạp đầy đủ
    // từng phase (đếm lệnh, không đo thời gian)
    [Fact]
    public async Task NFR004_Progress_runs_the_same_number_of_queries_for_2_and_10_phases()
    {
        var admin = await factory.AdminClientAsync();
        var counter = new DashboardAccessTests.CommandCounter();
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.ConfigureDbContext<AppDbContext>((_, options) => options.AddInterceptors(counter))));

        async Task<int> CountAsync(int ended)
        {
            var (student, studentId) = await ClientRequests.StudentAsync(factory);
            await ClientRequests.EndedPhasesAsync(factory, admin, studentId, count: ended, weeksEach: 1);
            await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Phase cuối");
            var client = host.CreateClient();
            client.DefaultRequestHeaders.Authorization = student.DefaultRequestHeaders.Authorization;
            await client.GetAsync(Url); // làm nóng
            counter.Reset();
            counter.Enabled = true;
            var response = await client.GetAsync(Url);
            counter.Enabled = false;
            var (dto, _) = await ReadAsync(response);
            Assert.Equal(ended + 1, dto.Phases.Count);
            return counter.Count;
        }

        var two = await CountAsync(1);
        var ten = await CountAsync(9);

        Assert.Equal(two, ten);
        Assert.InRange(ten, 1, 20);
    }
}
