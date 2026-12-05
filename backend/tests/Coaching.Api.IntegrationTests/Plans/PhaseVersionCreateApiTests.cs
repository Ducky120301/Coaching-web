using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionCreateApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private Task<int> VersionAuditRowsAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = 'phase.version_created'");

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-018: hiệu lực ngày mai → 201, Bản 2 chờ (4 set), hôm nay phase vẫn 3 set
    [Fact]
    public async Task BR001_Creating_a_version_for_tomorrow_keeps_it_pending()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        var response = await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "vai trái mỏi", PhaseVersionRequests.WithSets(phase, 4));

        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var versions = await PhaseVersionRequests.ListAsync(admin, phase.Id);
        Assert.Equal(new[] { (2, PhaseVersionStatuses.Pending), (1, PhaseVersionStatuses.Applied) }, versions.Select(v => (v.Number, v.Status)));
        Assert.Equal(4, (await PhaseVersionRequests.DetailAsync(admin, phase.Id, versions[0].Id)).Phase.Sessions[0].Exercises[0].Sets);
        Assert.Equal(3, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
        Assert.Equal(1, await VersionAuditRowsAsync(phase.Id));
    }

    // @BR-f06b-phien-ban-giao-an-008 @ADR-f06b-phien-ban-giao-an-002: hiệu lực hôm nay → phase đổi ngay, Bản 1 thành bản cũ
    [Fact]
    public async Task BR008_A_version_for_today_applies_now()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        var response = await PhaseVersionRequests.CreateAsync(admin, phase, Today, "vai trái mỏi", PhaseVersionRequests.WithSets(phase, 4));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(4, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
        Assert.Equal(new[] { PhaseVersionStatuses.Applied, PhaseVersionStatuses.Superseded },
            (await PhaseVersionRequests.ListAsync(admin, phase.Id)).Select(v => v.Status));
    }

    // @BR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-026: đổi số tuần / thiếu lý do / không đổi gì → 400,
    // không phiên bản mới, không dòng lịch sử
    [Fact]
    public async Task BR003_BR006_BR026_Invalid_versions_are_rejected_without_history()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "đổi lịch",
            PhaseVersionRequests.WithSets(phase, 4) with { Weeks = 3 }), HttpStatusCode.BadRequest, "phase.version_dates_fixed");
        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "   ",
            PhaseVersionRequests.WithSets(phase, 4)), HttpStatusCode.BadRequest, "phase.version_reason_required");
        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "ghi mốc",
            PhaseRequests.SaveCommand(phase)), HttpStatusCode.BadRequest, "phase.version_no_change");

        Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));
        Assert.Equal(0, await VersionAuditRowsAsync(phase.Id));
    }

    // @BR-f06b-phien-ban-giao-an-007: người tạo / thời điểm trong thân bị bỏ qua — ghi coach đang đăng nhập + giờ hệ thống
    [Fact]
    public async Task BR007_Creator_and_time_in_the_body_are_ignored()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        var response = await admin.PostAsJsonAsync(PhaseVersionRequests.VersionsUrl(phase.Id), new
        {
            version = phase.Version,
            effectiveDate = Today.AddDays(1),
            reason = "vai trái mỏi",
            content = PhaseVersionRequests.WithSets(phase, 4),
            createdBy = "Người lạ",
            createdAt = "2020-01-01T00:00:00Z",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var v2 = (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0];
        Assert.NotEqual("Người lạ", v2.CreatedBy);
        Assert.True(Math.Abs((v2.CreatedAt - DateTimeOffset.UtcNow).TotalMinutes) < 5, v2.CreatedAt.ToString("O"));
    }

    // @BR-f06b-phien-ban-giao-an-012: đã có bản chờ → 409 phase.version_pending_exists
    [Fact]
    public async Task BR012_A_second_pending_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(2), "chỉnh",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        var current = await PhaseRequests.GetAsync(admin, phase.Id);

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, current, Today.AddDays(4), "chỉnh thêm",
            PhaseVersionRequests.WithSets(current, 5)), HttpStatusCode.Conflict, "phase.version_pending_exists");
    }

    // @BR-f06b-phien-ban-giao-an-004: phase Nháp → 409 phase.version_not_running
    [Fact]
    public async Task BR004_A_draft_phase_takes_no_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Nháp");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(5));

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, draft, Today.AddDays(6), "chỉnh",
            PhaseVersionRequests.WithSets(draft, 4)), HttpStatusCode.Conflict, "phase.version_not_running");
    }

    // OQ-T3: phase Đang chạy từ trước v0.10.0 (không có phiên bản) → lần tạo đầu sinh Bản 1 (Hệ thống, hiệu lực ngày bắt đầu) rồi Bản 2
    [Fact]
    public async Task OQT3_A_running_phase_without_versions_gets_version_1_on_first_change()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Cũ");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(-3), weeks: 2);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        var running = await PhaseRequests.GetAsync(admin, draft.Id);

        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, running, Today.AddDays(1), "chỉnh",
            PhaseVersionRequests.WithSets(running, 4))).StatusCode);

        var versions = await PhaseVersionRequests.ListAsync(admin, draft.Id);
        Assert.Equal(new[] { 2, 1 }, versions.Select(v => v.Number));
        Assert.Equal((Today.AddDays(-3), PhaseAudit.SystemActorName), (versions[1].EffectiveDate, versions[1].CreatedBy));
    }

    // @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-020 OQ-T3: phase Đang chạy chưa có phiên bản mà bị từ chối → không để lại Bản 1,
    // không dòng lịch sử (kiểm hết rồi mới ghi, và rollback)
    [Fact]
    public async Task OQT3_A_rejected_create_on_a_phase_without_versions_leaves_no_version_and_no_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Cũ bị từ chối");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(-3), weeks: 2);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        var running = await PhaseRequests.GetAsync(admin, draft.Id);

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, running, Today.AddDays(1), "  ",
            PhaseVersionRequests.WithSets(running, 4)), HttpStatusCode.BadRequest, "phase.version_reason_required");

        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, draft.Id));
        Assert.Equal(0, await VersionAuditRowsAsync(draft.Id));
    }

    // NFR-f06b-phien-ban-giao-an-003: coach khác → 404, học viên → 403; phase không thêm phiên bản
    [Fact]
    public async Task NFR003_Only_the_owning_coach_creates_versions()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await PhaseVersionRequests.CreateAsync(otherCoach, phase, Today.AddDays(1), "x",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseVersionRequests.CreateAsync(student, phase, Today.AddDays(1), "x",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));
    }
}
