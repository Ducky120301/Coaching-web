using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-010: kết thúc phase + phase kế tiếp qua API thật.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseEndApiTests(ApiFactory factory)
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    private static string EndUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/end";

    private static async Task<HttpResponseMessage> EndAsync(HttpClient client, PhaseDetailDto current, string? nextStart = null,
        string? reason = null) =>
        await client.PostAsJsonAsync(EndUrl(current.Id), new { version = current.Version, nextStart, reason, conclusion = "Hoàn thành phase" });

    /// <summary>200 EndPhaseResultDto (phase vừa kết thúc + phase kế tiếp).</summary>
    private static async Task<EndPhaseResultDto> ResultAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<EndPhaseResultDto>())!;
    }

    private Task<PhaseDetailDto> DraftAsync(HttpClient admin, Guid studentId, string name, DateOnly start, int weeks = 4) =>
        PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command(name, start, weeks));

    /// <summary>Số dòng lịch sử <paramref name="action"/> của phase do coach ghi (ActorUserId có giá trị).</summary>
    private Task<int> AuditAsync(Guid phaseId, string action) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = {action} AND [ActorUserId] IS NOT NULL");

    /// <summary>Mọi dòng lịch sử của phase, bất kể hành động / người ghi.</summary>
    private Task<int> AnyAuditAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()}");

    private async Task<(string Status, DateOnly? EndedOn)> InDbAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var phase = await db.Phases.AsNoTracking().SingleAsync(p => p.Id == phaseId);
        return (phase.Status.ToString(), phase.EndedOn);
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-023: kết thúc (không lý do) → 200
    // EndPhaseResultDto: phase Kết thúc, ngày kết thúc thực tế = hôm nay (giờ VN), version mới, không phase kế tiếp; một dòng lịch sử do coach
    [Fact]
    public async Task BR019_Coach_ends_a_running_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);

        var result = await ResultAsync(await EndAsync(admin, current));

        var ended = result.Phase;
        Assert.Null(result.Next);
        Assert.Equal(("Ended", (DateOnly?)Today), (ended.Status, ended.EndedOn));
        Assert.NotEqual(current.Version, ended.Version);
        Assert.Equal(("Ended", (DateOnly?)Today), await InDbAsync(phase2.Id));
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));

        // @BR-f06a-phat-hanh-vong-doi-022: kết thúc lần nữa → 409, ngày kết thúc giữ nguyên
        await PhaseRequests.AssertProblemAsync(await EndAsync(admin, ended), HttpStatusCode.Conflict, "phase.end_not_running");
    }

    // NFR-f06a-phat-hanh-vong-doi-003 @ADR-f06a-phat-hanh-vong-doi-010: lần kết thúc hỏng ở bước lưu (version cũ → 409 phase.version_conflict)
    // SAU khi phase kế tiếp quá hẹn đã chạy trong bộ nhớ → rollback cả hai: phase 2 vẫn chạy, phase 3 vẫn đã lên lịch, không dòng lịch sử
    // nào; kết thúc lại bằng version mới → phase 3 chạy từ hôm nay, hai dòng lịch sử do coach (BR-024)
    [Fact]
    public async Task NFR003_Failed_end_changes_nothing_then_ending_again_works()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31)); // hết dự kiến T-4
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3));  // quá hẹn, T-3…T+24
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        var stale = await PhaseRequests.GetAsync(admin, phase2.Id);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running"); // UPDATE → rowversion tăng

        var rejected = await EndAsync(admin, stale, "today");

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));
        Assert.Equal(("Scheduled", (DateOnly?)null), await InDbAsync(phase3.Id));
        Assert.Equal(0, await AnyAuditAsync(phase2.Id));
        Assert.Equal(0, await AnyAuditAsync(phase3.Id));

        var result = await ResultAsync(await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), "today"));

        Assert.Equal("Ended", result.Phase.Status);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", Today, false, null), result.Next);
        var next = await PhaseRequests.GetAsync(admin, phase3.Id);
        Assert.Equal(("Running", Today), (next.Status, next.StartDate));
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));
        Assert.Equal(1, await AuditAsync(phase3.Id, "phase.activated"));
    }

    // Regression (final review C1): phase kế tiếp được TẠO TRƯỚC phase hiện tại (Id nhỏ hơn) — EF gửi UPDATE theo thứ tự khoá chính nên phase kế
    // tiếp sẽ thành Running khi phase hiện tại còn Running trong DB → vi phạm UX_Phases_ProgramId_Running nếu không lưu phase vừa End trước.
    [Fact]
    public async Task BR024_Ending_works_when_next_phase_was_created_before_the_current_one()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3)); // tạo trước → Id nhỏ hơn
        await Task.Delay(20);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31));
        Assert.True(phase3.Id.CompareTo(phase2.Id) < 0);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var result = await ResultAsync(await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), "today"));

        Assert.Equal("Ended", result.Phase.Status);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", Today, false, null), result.Next);
        Assert.Equal(("Ended", (DateOnly?)Today), await InDbAsync(phase2.Id));
        Assert.Equal("Running", (await InDbAsync(phase3.Id)).Status);
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));
        Assert.Equal(1, await AuditAsync(phase3.Id, "phase.activated"));
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08) @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-027: phase 3 quá hẹn (T-3…T+24) bắt
    // đầu hôm nay sẽ chồng phase 4 (hẹn T+25) → không từ chối: phase 3 chạy theo ngày đã hẹn, kết quả báo keptScheduledStart + tên phase 4;
    // phase 4 giữ Đã lên lịch; hai dòng lịch sử do coach
    [Fact]
    public async Task BR026_Next_phase_keeps_its_booked_start_when_today_would_overlap()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31)); // hết dự kiến T-4
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3));  // T-3…T+24
        var phase4 = await DraftAsync(admin, student.Id, "Phase 4", Today.AddDays(25));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, phase4.Id, "Scheduled");

        var result = await ResultAsync(await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), "today"));

        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", Today.AddDays(-3), true, "Phase 4"), result.Next);
        var next = await PhaseRequests.GetAsync(admin, phase3.Id);
        Assert.Equal(("Running", Today.AddDays(-3)), (next.Status, next.StartDate));
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, phase4.Id)).Status);
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));
        Assert.Equal(1, await AuditAsync(phase3.Id, "phase.activated"));
    }

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — > 500 ký tự → 400 phase.end_reason_too_long, phase vẫn chạy; lý do (đã trim)
    // nằm ở dòng lịch sử "Đang chạy → Kết thúc"
    [Fact]
    public async Task BR023_Optional_reason_is_limited_and_kept_in_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);

        var tooLong = await EndAsync(admin, current, reason: new string('a', 501));

        await PhaseRequests.AssertProblemAsync(tooLong, HttpStatusCode.BadRequest, "phase.end_reason_too_long");
        Assert.Equal("Lý do kết thúc tối đa 500 ký tự.", await PhaseRequests.TitleAsync(tooLong));
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));

        await ResultAsync(await EndAsync(admin, current, reason: "  Học viên chấn thương vai  "));

        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, phase2.Id), r => r.Action == PhaseAudit.Ended);
        Assert.Equal(("Running", "Ended", "Học viên chấn thương vai"), (row.From, row.To, row.Reason));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: nextStart khác "today" / "scheduled" → 400, phase vẫn chạy
    [Fact]
    public async Task BR025_Other_next_start_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");

        var response = await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), Today.AddDays(-1).ToString("yyyy-MM-dd"));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.next_start_invalid");
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-010 (ADR-f06a-phat-hanh-vong-doi-009, OQ-T1): học viên đã kết thúc coaching → kết thúc được phase đang
    // chạy, phase kế tiếp quá hẹn không chạy
    [Fact]
    public async Task ADR010_Ended_student_phase_ends_without_starting_the_next()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-30));
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-2));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        var response = await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Ended", (await InDbAsync(phase2.Id)).Status);
        Assert.Equal("Scheduled", (await InDbAsync(phase3.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-021: phase đang chạy quá ngày kết thúc dự kiến không tự kết thúc — đọc danh sách / chi tiết, worker quét
    [Fact]
    public async Task BR021_Running_phase_past_its_planned_end_keeps_running()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-40)); // hết dự kiến T-13
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");

        Assert.Equal("Running", (await PhaseRequests.ListAsync(admin, student.Id)).Single().Status);
        Assert.Equal("Running", (await PhaseRequests.GetAsync(admin, phase2.Id)).Status);
        await factory.Services.GetRequiredService<PhaseActivationWorker>().RunOnceAsync();
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));
    }

    // NFR-f06a-phat-hanh-vong-doi-005: học viên gọi /api/admin → 403; phase của coach khác → 404 phase.not_found
    [Fact]
    public async Task NFR005_Only_the_owning_coach_can_end()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);

        var asStudent = await EndAsync(await ExerciseRequests.StudentClientAsync(factory), current);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var asOtherCoach = await EndAsync(otherCoach, current);

        Assert.Equal(HttpStatusCode.Forbidden, asStudent.StatusCode);
        await PhaseRequests.AssertProblemAsync(asOtherCoach, HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal("Running", (await InDbAsync(phase2.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-010: version cũ (phase vừa được ghi ở nơi khác) → 409 phase.version_conflict, phase vẫn chạy
    [Fact]
    public async Task ADR010_Stale_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var stale = await PhaseRequests.GetAsync(admin, phase2.Id);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running"); // UPDATE → rowversion tăng

        await PhaseRequests.AssertProblemAsync(await EndAsync(admin, stale), HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Running", (await InDbAsync(phase2.Id)).Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-002 NFR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-003 (tech-design §6 "end song song
    // RunAsync"): coach kết thúc phase 2 đúng lúc tự chuyển chạy cho cùng chương trình → khoá chương trình tuần tự hoá hai đường: kết thúc
    // thành công, phase 3 (quá hẹn) Đang chạy đúng một lần, đúng một dòng "phase.activated", chương trình ≤ 1 phase Đang chạy
    [Fact]
    public async Task NFR002_End_in_parallel_with_activation_runs_the_next_phase_once()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31)); // T-31…T-4
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3));  // quá hẹn, không chồng phase 2
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);   // phase đang xem Running → không tự chuyển khi đọc
        Guid programId;
        await using (var read = factory.Services.CreateAsyncScope())
            programId = await read.ServiceProvider.GetRequiredService<AppDbContext>().Phases.AsNoTracking()
                .Where(p => p.Id == phase2.Id).Select(p => p.ProgramId).SingleAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var activation = scope.ServiceProvider.GetRequiredService<PhaseActivation>();
        var ending = EndAsync(admin, current, "scheduled");
        var running = activation.RunAsync(programId);
        await Task.WhenAll(ending, running);

        Assert.Equal(HttpStatusCode.OK, (await ending).StatusCode);
        Assert.Equal("Ended", (await InDbAsync(phase2.Id)).Status);
        Assert.Equal("Running", (await InDbAsync(phase3.Id)).Status);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phase3.Id.ToString()} AND [Action] = 'phase.activated'"));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [ProgramId] = {programId} AND [Status] = 'Running'"));
    }
}
