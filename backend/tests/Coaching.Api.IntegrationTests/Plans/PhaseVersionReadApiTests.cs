using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionReadApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task MoveStartAsync(Guid phaseId, DateOnly start)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [StartDate] = {start.ToDateTime(TimeOnly.MinValue)} WHERE [Id] = {phaseId}");
    }

    // @BR-f06b-phien-ban-giao-an-021: phát hành chạy ngay → đúng Bản 1 đang áp dụng, hiệu lực ngày bắt đầu, lý do / tóm tắt "Phát hành ban đầu", của coach
    [Fact]
    public async Task BR021_Publishing_a_phase_that_runs_now_gives_version_1()
    {
        var admin = await factory.AdminClientAsync();
        var start = Today.AddDays(-3);
        var phase = await PhaseVersionRequests.RunningAsync(admin, start);

        var v1 = Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));

        Assert.Equal((1, start, "Phát hành ban đầu", PhaseVersionStatuses.Applied), (v1.Number, v1.EffectiveDate, v1.Reason, v1.Status));
        Assert.Equal(new[] { "Phát hành ban đầu" }, v1.Changes);
        Assert.False(string.IsNullOrEmpty(v1.CreatedBy));
        Assert.NotEqual(PhaseAudit.SystemActorName, v1.CreatedBy);
        Assert.Equal(TimeSpan.FromHours(7), v1.CreatedAt.Offset);
    }

    // @BR-f06b-phien-ban-giao-an-022: phase Nháp và Đã lên lịch không có phiên bản nào
    [Fact]
    public async Task BR022_Draft_and_scheduled_phases_have_no_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Chưa chạy");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(10));
        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, draft.Id));

        var scheduled = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);

        Assert.Equal("Scheduled", scheduled.Status);
        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, scheduled.Id));
    }

    // @BR-f06b-phien-ban-giao-an-021: phase Đã lên lịch tới hẹn → mở phase (tự chuyển khi đọc) → Bản 1 của Hệ thống, hiệu lực ngày bắt đầu
    [Fact]
    public async Task BR021_Activation_on_read_gives_version_1_by_the_system()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Tự chạy");
        var scheduled = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7)));
        await MoveStartAsync(scheduled.Id, Today);

        var opened = await PhaseRequests.GetAsync(admin, scheduled.Id);

        Assert.Equal("Running", opened.Status);
        var v1 = Assert.Single(await PhaseVersionRequests.ListAsync(admin, scheduled.Id));
        Assert.Equal((Today, PhaseAudit.SystemActorName), (v1.EffectiveDate, v1.CreatedBy));
    }

    // @BR-f06b-phien-ban-giao-an-017: trước ngày bắt đầu không có bản áp dụng; từ ngày bắt đầu là Bản 1. @ADR-f06b-phien-ban-giao-an-001: bản chụp
    // đi qua DB (JSON) rồi dựng lại ra đúng nội dung phase lúc chạy
    [Fact]
    public async Task BR017_Content_on_a_date_uses_version_1_from_the_start_date()
    {
        var admin = await factory.AdminClientAsync();
        var start = Today.AddDays(-3);
        var phase = await PhaseVersionRequests.RunningAsync(admin, start);

        var before = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, start.AddDays(-1));
        var onStart = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, start);
        var v1 = Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));
        var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v1.Id);

        Assert.Null(before.VersionNumber);
        Assert.Null(before.Phase);
        Assert.Equal(1, onStart.VersionNumber);
        Assert.Equal((phase.Name, "Running", phase.Version), (detail.Phase.Name, detail.Phase.Status, detail.Phase.Version));
        Assert.Equal(JsonSerializer.Serialize(phase.Sessions), JsonSerializer.Serialize(detail.Phase.Sessions));
        Assert.Equal(JsonSerializer.Serialize(phase.Menu), JsonSerializer.Serialize(detail.Phase.Menu));
        Assert.Equal(JsonSerializer.Serialize(phase.Sessions), JsonSerializer.Serialize(onStart.Phase!.Sessions));
    }

    // @BR-f06b-phien-ban-giao-an-017 @BR-f10-chuyen-phase-015: phase Tạm dừng (live) không có phiên bản (chạy từ trước F06b), ngày trước ngày bắt đầu → không có nội dung
    [Fact]
    public async Task BR017_A_paused_phase_without_versions_has_no_content_before_its_start()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Tạm dừng Cũ");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(-3), weeks: 2);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Paused");

        var before = await PhaseVersionRequests.ContentOnAsync(admin, draft.Id, Today.AddDays(-4));
        var onStart = await PhaseVersionRequests.ContentOnAsync(admin, draft.Id, Today.AddDays(-3));

        Assert.Null(before.Phase);
        Assert.NotNull(onStart.Phase);
    }

    // NFR-f06b-phien-ban-giao-an-003 (Task 3 sở hữu): phase của coach khác → 404; học viên → 403; phiên bản lạ → 404 phase.version_not_found
    [Fact]
    public async Task NFR003_Versions_are_only_visible_to_the_owning_coach()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await otherCoach.GetAsync(PhaseVersionRequests.VersionsUrl(phase.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(PhaseVersionRequests.VersionsUrl(phase.Id))).StatusCode);
        await PhaseRequests.AssertProblemAsync(await admin.GetAsync(PhaseVersionRequests.VersionUrl(phase.Id, Guid.NewGuid())),
            HttpStatusCode.NotFound, "phase.version_not_found");
    }
}
