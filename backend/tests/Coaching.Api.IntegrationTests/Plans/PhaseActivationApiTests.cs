using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-005: tự chuyển Đã lên lịch → Đang chạy khi coach đọc danh sách / chi tiết, và trước khi phát hành.
/// Trạng thái dựng bằng SQL (PhaseRequests.SetStatusAsync) — tạo hết phase nháp TRƯỚC rồi mới đổi trạng thái (tránh 409 chồng ngày).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseActivationApiTests(ApiFactory factory)
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    private static async Task<PhaseDetailDto> DraftAsync(HttpClient admin, Guid studentId, string name, DateOnly start, int weeks = 4) =>
        await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command(name, start, weeks));

    private Task<int> ActivatedBySystemAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = 'phase.activated' AND [ActorUserId] IS NULL");

    private static async Task<string> StatusInListAsync(HttpClient admin, Guid studentId, Guid phaseId) =>
        (await PhaseRequests.ListAsync(admin, studentId)).Single(p => p.Id == phaseId).Status;

    // @BR-f06a-phat-hanh-vong-doi-015 NFR-f06a-phat-hanh-vong-doi-001: mở màn Giáo án lúc phase đã tới hẹn → Đang chạy, giữ ngày hẹn,
    // đúng một dòng lịch sử do Hệ thống dù đọc lại nhiều lần
    [Fact]
    public async Task BR015_Listing_runs_the_due_phase_once_as_system()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today);
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        Assert.Equal("Running", await StatusInListAsync(admin, student.Id, phase3.Id));
        Assert.Equal("Running", await StatusInListAsync(admin, student.Id, phase3.Id));

        Assert.Equal(Today, (await PhaseRequests.GetAsync(admin, phase3.Id)).StartDate);
        Assert.Equal(1, await ActivatedBySystemAsync(phase3.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005: mở thẳng phase (chi tiết) đã quá hẹn → Đang chạy; phase hẹn ngày
    // mai vẫn Đã lên lịch
    [Fact]
    public async Task BR015_Opening_a_due_phase_runs_it_and_a_future_one_waits()
    {
        var admin = await factory.AdminClientAsync();
        var waiting = await StudentRequests.CreateAsync(admin);
        var due = await StudentRequests.CreateAsync(admin);
        var tomorrow = await DraftAsync(admin, waiting.Id, "Phase ngày mai", Today.AddDays(1));
        var overdue = await DraftAsync(admin, due.Id, "Phase quá hẹn", Today.AddDays(-2));
        await PhaseRequests.SetStatusAsync(factory, tomorrow.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, overdue.Id, "Scheduled");

        var opened = await PhaseRequests.GetAsync(admin, overdue.Id);
        Assert.Equal(("Running", Today.AddDays(-2)), (opened.Status, opened.StartDate));

        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, tomorrow.Id)).Status);
        Assert.Equal("Scheduled", await StatusInListAsync(admin, waiting.Id, tomorrow.Id));
        Assert.Equal(0, await ActivatedBySystemAsync(tomorrow.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-016 @BR-f06a-phat-hanh-vong-doi-021: phase trước còn chạy (kể cả đã qua ngày kết thúc dự kiến) →
    // phase kế tiếp đã tới hẹn vẫn chờ
    [Fact]
    public async Task BR016_Running_phase_keeps_the_next_one_waiting()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-14), weeks: 2); // hết dự kiến hôm qua
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var list = await PhaseRequests.ListAsync(admin, student.Id);

        Assert.Equal(new[] { ("Phase 2", "Running"), ("Phase 3", "Scheduled") }, list.Select(p => (p.Name, p.Status)));
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, phase3.Id)).Status);
        Assert.Equal(0, await ActivatedBySystemAsync(phase3.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-017: hai phase cùng quá hẹn → chỉ phase hẹn sớm nhất chạy
    [Fact]
    public async Task BR017_Only_the_earliest_due_phase_runs()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-9), weeks: 1);
        var phase4 = await DraftAsync(admin, student.Id, "Phase 4", Today.AddDays(-2));
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, phase4.Id, "Scheduled");

        var list = await PhaseRequests.ListAsync(admin, student.Id);

        Assert.Equal(new[] { ("Phase 3", "Running"), ("Phase 4", "Scheduled") }, list.Select(p => (p.Name, p.Status)));
    }

    // @BR-f06a-phat-hanh-vong-doi-018: học viên đã kết thúc coaching → phase hẹn không tự chạy; tạm dừng → vẫn chạy
    [Theory]
    [InlineData("Ended", "Scheduled")]
    [InlineData("Paused", "Running")]
    public async Task BR018_Coaching_status_decides_whether_the_phase_runs(string coaching, string expected)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today);
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, coaching);

        Assert.Equal(expected, await StatusInListAsync(admin, student.Id, phase3.Id));
        Assert.Equal(expected, (await PhaseRequests.GetAsync(admin, phase3.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-017 @ADR-f06a-phat-hanh-vong-doi-004: chưa ai mở màn từ lúc phase 3 tới hẹn, coach phát hành phase 4
    // bắt đầu hôm nay → phase 3 (hẹn sớm hơn) chạy trước trong cùng lần phát hành nên phase 4 bị từ chối 409 phase.running_exists nêu
    // phase 3 (BR-013, OQ-05) — không phải phase 4 giành chỗ Đang chạy. Lần phát hành rollback; mở phase 3 → tự chuyển khi đọc
    [Fact]
    public async Task BR017_Publish_first_runs_the_overdue_scheduled_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bench"));
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-9), weeks: 1);
        var phase4 = await DraftAsync(admin, student.Id, "Phase 4", Today, weeks: 1);
        phase4 = await SessionExerciseRequests.SaveOkAsync(admin, phase4,
            [new SessionDraft(null, "Push", null, null, null, null, 0, [SessionExerciseRequests.Row(exercise.Id)])]);
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var response = await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase4.Id)}/publish",
            new { version = phase4.Version, startToday = false });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Equal("Phase Phase 3 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.",
            await PhaseRequests.TitleAsync(response));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, phase4.Id)).Status);
        Assert.Equal("Running", (await PhaseRequests.GetAsync(admin, phase3.Id)).Status);
        Assert.Equal(1, await ActivatedBySystemAsync(phase3.Id));
    }
}
