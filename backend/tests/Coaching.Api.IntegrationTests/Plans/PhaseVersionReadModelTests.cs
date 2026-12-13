using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionReadModelTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task MakeDueAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [PhaseVersions] SET [EffectiveDate] = {Today.ToDateTime(TimeOnly.MinValue)} WHERE [PhaseId] = {phaseId} AND [Status] = 'Pending'");
    }

    private static async Task<PhaseDetailDto> CloneAsync(HttpClient admin, Guid sourceId, DateOnly start)
    {
        var target = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var response = await admin.PostAsJsonAsync($"/api/admin/students/{target.Id}/phases/clone", new ClonePhaseCommand(sourceId, start));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    // @BR-f06b-phien-ban-giao-an-023: qua ngày hiệu lực của bản đổi tên → danh sách + chi tiết phase hôm nay mang tên mới; ngày trước đó vẫn tên cũ
    [Fact]
    public async Task BR023_Todays_name_follows_the_version_in_effect()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(2), "giảm tải",
            PhaseVersionRequests.WithSets(phase, 4) with { Name = "Phase 3 — giảm tải" })).StatusCode);
        await MakeDueAsync(phase.Id);

        var list = await PhaseRequests.ListAsync(admin, phase.StudentId);

        Assert.Equal("Phase 3 — giảm tải", Assert.Single(list).Name);
        Assert.Equal("Phase 3 — giảm tải", (await PhaseRequests.GetAsync(admin, phase.Id)).Name);
        Assert.Equal(phase.Name, (await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(-1))).Phase!.Name);
    }

    // @BR-f06b-phien-ban-giao-an-024: kết thúc hôm nay khi Bản 2 đang áp dụng và Bản 3 chờ → nội dung hiện tại + mọi ngày sau là Bản 2
    [Fact]
    public async Task BR024_An_ended_phase_keeps_the_version_applied_on_its_end_date()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, phase, Today, "b2",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        var applied = await PhaseRequests.GetAsync(admin, phase.Id);
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, applied, Today.AddDays(2), "b3",
            PhaseVersionRequests.WithSets(applied, 5))).StatusCode);
        var beforeEnd = await PhaseRequests.GetAsync(admin, phase.Id);

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end",
            new { version = beforeEnd.Version, conclusion = "Hoàn thành phase" })).StatusCode);

        var ended = await PhaseRequests.GetAsync(admin, phase.Id);
        var later = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(5));
        Assert.Equal(("Ended", 4, 2), (ended.Status, ended.Sessions[0].Exercises[0].Sets, ended.CurrentVersion!.Number));
        Assert.Equal((2, 4), (later.VersionNumber, later.Phase!.Sessions[0].Exercises[0].Sets));
    }

    // @BR-f06b-phien-ban-giao-an-025: nhân bản phase có bản chờ → mang nội dung bản chờ, không phiên bản; bản chờ đã huỷ → mang Bản 1
    [Fact]
    public async Task BR025_A_clone_takes_the_latest_version_that_is_not_cancelled()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var fromPending = await CloneAsync(admin, phase.Id, Today.AddDays(40));
        Assert.Equal(HttpStatusCode.OK, (await PhaseVersionRequests.CancelAsync(admin, phase, v2)).StatusCode);
        var fromVersion1 = await CloneAsync(admin, phase.Id, Today.AddDays(40));

        Assert.Equal(("Draft", 4), (fromPending.Status, fromPending.Sessions[0].Exercises[0].Sets));
        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, fromPending.Id));
        Assert.Equal(3, fromVersion1.Sessions[0].Exercises[0].Sets);
    }

    // @ADR-f06b-phien-ban-giao-an-007: chi tiết phase có bản đang áp dụng và bản chờ (web hiện câu trạng thái, nút sửa / huỷ bản chờ)
    [Fact]
    public async Task BR012_Phase_detail_carries_the_current_and_pending_versions()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        Assert.Equal(new PhaseVersionMetaDto(1, Today.AddDays(-3)), phase.CurrentVersion);
        Assert.Equal(new PendingVersionDto(v2, 2, Today.AddDays(2), "vai trái mỏi"), phase.PendingVersion);
    }

    // NFR-f06b-phien-ban-giao-an-001: một nguồn — nội dung "hôm nay" qua GET …/content?date=hôm nay (VersionOn) trùng chi tiết phase (bảng nội dung)
    // và số bản trùng currentVersion; "hôm nay" là ngày giờ Việt Nam của IClock
    [Fact]
    public async Task NFR001_Content_on_today_and_the_phase_detail_agree()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        var clockToday = factory.Services.GetRequiredService<IClock>().Today; // final review T5-1: IClock của factory, không đồng hồ thật (lệch quanh 00:00 VN)

        var onToday = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today);

        Assert.Equal(clockToday, onToday.Date);
        Assert.Equal(phase.CurrentVersion!.Number, onToday.VersionNumber);
        Assert.Equal(JsonSerializer.Serialize(phase.Sessions), JsonSerializer.Serialize(onToday.Phase!.Sessions));
        Assert.Equal(2, (await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(2))).VersionNumber);
    }

    // NFR-f06b-phien-ban-giao-an-004: tạo, sửa, huỷ, xem danh sách phiên bản p95 < 500 ms với phase 4 tuần × 7 buổi × 10 bài (chạy tay)
    [Fact]
    [Trait("Category", "manual")]
    public async Task NFR004_Version_commands_and_list_are_fast_on_a_full_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Hiệu năng");
        var exercises = new List<Guid>();
        for (var i = 0; i < 10; i++)
            exercises.Add((await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bài"))).Id);
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase lớn", Today.AddDays(-3), 4, 7));
        var full = await SessionExerciseRequests.SaveOkAsync(admin, draft, Enumerable.Range(0, 7)
            .Select(day => new SessionDraft(null, $"Buổi {day + 1}", null, null, null, null, day,
                exercises.Select(id => SessionExerciseRequests.Row(id)).ToList()))
            .ToList());
        var phase = await PhaseLifecycleRequests.PublishOkAsync(admin, full);
        var timings = new Dictionary<string, List<long>> { ["create"] = [], ["update"] = [], ["cancel"] = [], ["list"] = [] };

        async Task<T> TimeAsync<T>(string name, Func<Task<T>> call)
        {
            var watch = Stopwatch.StartNew();
            var result = await call();
            timings[name].Add(watch.ElapsedMilliseconds);
            return result;
        }

        for (var i = 0; i < 20; i++)
        {
            var created = await TimeAsync("create", () => PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "đo",
                PhaseVersionRequests.WithSets(phase, 4)));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var versions = await TimeAsync("list", () => PhaseVersionRequests.ListAsync(admin, phase.Id));
            var current = (await created.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
            var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, versions[0].Id);
            var updated = await TimeAsync("update", () => PhaseVersionRequests.UpdateAsync(admin, current, versions[0].Id, Today.AddDays(2), "đo",
                PhaseVersionRequests.WithSets(detail.Phase, 5)));
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            current = (await updated.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
            var cancelled = await TimeAsync("cancel", () => PhaseVersionRequests.CancelAsync(admin, current, versions[0].Id));
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
            phase = (await cancelled.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        }

        foreach (var (name, values) in timings)
        {
            var sorted = values.Order().ToList();
            var p95 = sorted[(int)Math.Ceiling(0.95 * sorted.Count) - 1];
            Assert.True(p95 < 500, $"{name}: p95 = {p95} ms ({string.Join(", ", sorted)})");
        }
    }
}
