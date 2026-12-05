using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseLifecycleApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private static string DayMonth(DateOnly date) => date.ToString("dd/MM", CultureInfo.InvariantCulture);

    // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-011: bắt đầu hôm nay, chưa có phase chạy →
    // 200 Đang chạy kèm version mới; lịch sử đúng một dòng "Nháp → Đang chạy" của coach, giờ VN
    [Fact]
    public async Task BR012_Publishing_a_draft_starting_today_runs_it_with_one_history_row()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today);

        var published = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);

        Assert.Equal(("Running", Today, (DateOnly?)null), (published.Status, published.StartDate, published.EndedOn));
        Assert.NotEqual(draft.Version, published.Version);
        Assert.Equal("Running", Assert.Single(await PhaseRequests.ListAsync(admin, student.Id)).Status);
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, draft.Id));
        Assert.Equal((PhaseAudit.Published, "Draft", "Running", (DateOnly?)Today, false),
            (row.Action, row.From, row.To, row.StartDate, row.BySystem));
        Assert.False(string.IsNullOrEmpty(row.ActorName));
        Assert.NotEqual(PhaseAudit.SystemActorName, row.ActorName);
        Assert.Equal(TimeSpan.FromHours(7), row.OccurredAt.Offset);
    }

    // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch giữ ngày; @ADR-f06a-phat-hanh-vong-doi-011 (ADR-013):
    // startToday = true → bắt đầu hôm nay, Đang chạy
    [Fact]
    public async Task BR014_Future_start_is_scheduled_and_start_today_runs_from_today()
    {
        var admin = await factory.AdminClientAsync();
        var first = await StudentRequests.CreateAsync(admin);
        var second = await StudentRequests.CreateAsync(admin);
        var later = Today.AddDays(7);

        var scheduled = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, first.Id, later));
        var now = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, second.Id, later), startToday: true);

        Assert.Equal(("Scheduled", later), (scheduled.Status, scheduled.StartDate));
        Assert.Equal(("Running", Today), (now.Status, now.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-002: chưa có buổi → 400
    // phase.not_publishable + issues; phase vẫn Nháp, không có dòng AuditLogs
    [Fact]
    public async Task BR003_Blocked_publish_returns_issues_and_writes_no_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1", Today.AddDays(5)));

        var response = await PhaseLifecycleRequests.PublishAsync(admin, draft);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.not_publishable");
        Assert.Equal("Phase chưa đủ điều kiện phát hành.", await PhaseRequests.TitleAsync(response));
        var issue = Assert.Single(await PhaseLifecycleRequests.IssuesAsync(response));
        Assert.Equal(("no_sessions", "Phase chưa có buổi tập nào được xếp vào lịch tuần."), (issue.Code, issue.Text));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, draft.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-007: hai nháp cùng ngày — phát hành 3A rồi 3B → 409 phase.overlaps nêu 3A + khoảng ngày; 3B vẫn Nháp
    [Fact]
    public async Task BR007_Second_draft_over_the_same_dates_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var start = Today.AddDays(7);
        var phase3A = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, name: "Phase 3A");
        var phase3B = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, name: "Phase 3B");
        await PhaseLifecycleRequests.PublishOkAsync(admin, phase3A);

        var response = await PhaseLifecycleRequests.PublishAsync(admin, phase3B);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal($"Trùng ngày với phase Phase 3A ({DayMonth(phase3A.StartDate)}–{DayMonth(phase3A.EndDate)}).",
            await PhaseRequests.TitleAsync(response));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, phase3B.Id)).Status);
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, phase3B.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-001: phát hành lần hai (version mới) → 409 phase.publish_not_draft, lịch sử vẫn một dòng
    [Fact]
    public async Task BR001_Publishing_twice_is_a_conflict()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var published = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7)));

        var response = await PhaseLifecycleRequests.PublishAsync(admin, published);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.publish_not_draft");
        Assert.Equal("Chỉ phát hành được phase Nháp.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(1, await PhaseLifecycleRequests.AuditRowsAsync(factory, published.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): phase đã qua toàn bộ ngày dự kiến (T-7…T-1) vẫn phát hành được → Đang chạy;
    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): còn phase đó Đang chạy, nháp bắt đầu hôm nay → publish-check có dòng block running_exists,
    // POST …/publish → 409 phase.running_exists nêu tên phase đang chạy; nháp vẫn Nháp, không có dòng lịch sử
    [Fact]
    public async Task BR013_Publishing_from_today_while_a_phase_runs_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var past = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(-7), name: "Phase 2"));
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today, name: "Phase 3");

        var check = await PhaseLifecycleRequests.CheckAsync(admin, draft.Id);
        var response = await PhaseLifecycleRequests.PublishAsync(admin, draft);

        const string title = "Phase Phase 2 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.";
        Assert.Equal(("Running", Today.AddDays(-7)), (past.Status, past.StartDate));
        Assert.Equal((false, true, "Phase 2"), (check.CanPublish, check.ProgramHasRunning, check.RunningPhaseName));
        Assert.Contains(check.Items, i => (i.Level, i.Code, i.Text) == ("block", "running_exists", title));
        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, draft.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-002: học viên đã kết thúc coaching → 409 phase.student_ended, phase vẫn Nháp
    [Fact]
    public async Task BR002_Phase_of_an_ended_student_is_not_published()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        var response = await PhaseLifecycleRequests.PublishAsync(admin, draft);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-011: thiếu version → 400 phase.version_required; version cũ → 409 phase.version_conflict
    [Fact]
    public async Task ADR011_Publish_requires_the_current_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));

        await PhaseRequests.AssertProblemAsync(
            await admin.PostAsJsonAsync(PhaseLifecycleRequests.PublishUrl(draft.Id), new { startToday = (bool?)null }),
            HttpStatusCode.BadRequest, "phase.version_required");

        await PhaseRequests.SaveOkAsync(admin, draft, c => c with { Goal = "Tăng cơ" });
        await PhaseRequests.AssertProblemAsync(await PhaseLifecycleRequests.PublishAsync(admin, draft),
            HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-011: publish-check — phase chưa có buổi: canPublish = false, dòng block
    // no_sessions; phase đủ điều kiện: không dòng block, xem trước = ngày đầu tiên học viên thấy (max(bắt đầu, hôm nay)) + buổi hôm đó
    [Fact]
    public async Task ADR002_Publish_check_lists_blockers_and_previews_the_first_day()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var empty = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase trống", Today.AddDays(30)));
        var ready = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today, name: "Phase hôm nay");
        var future = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(3), name: "Phase sau");

        var blocked = await PhaseLifecycleRequests.CheckAsync(admin, empty.Id);
        var now = await PhaseLifecycleRequests.CheckAsync(admin, ready.Id);
        var later = await PhaseLifecycleRequests.CheckAsync(admin, future.Id);

        Assert.False(blocked.CanPublish);
        Assert.Contains(blocked.Items, i => (i.Level, i.Code) == ("block", "no_sessions"));
        Assert.Equal((empty.Id, "Phase trống", "Draft", empty.Version, Today), (blocked.PhaseId, blocked.PhaseName, blocked.Status, blocked.Version, blocked.Today));

        Assert.True(now.CanPublish);
        Assert.DoesNotContain(now.Items, i => i.Level == "block");
        Assert.Equal((Today, "Full body", 1), (now.Preview.Date, now.Preview.Session!.Name, now.Preview.Session.ExerciseCount));
        Assert.False(now.ProgramHasRunning);

        Assert.Equal((Today.AddDays(3), "Full body"), (later.Preview.Date, later.Preview.Session!.Name));

        // PO chốt 2026-12-05: chỉ phase bắt đầu sau hôm nay mới có bản xem trước "Phát hành ngay", ngày = hôm nay
        Assert.Null(now.PreviewToday);
        Assert.Equal(Today, later.PreviewToday!.Date);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: học viên gọi publish-check / publish / history → 403; phase không đổi
    [Fact]
    public async Task NFR005_Student_cannot_check_publish_or_read_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));
        var client = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(PhaseLifecycleRequests.PublishCheckUrl(draft.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseLifecycleRequests.PublishAsync(client, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(PhaseLifecycleRequests.HistoryUrl(draft.Id))).StatusCode);
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác → 404 phase.not_found ở cả ba endpoint; phase không đổi
    [Fact]
    public async Task NFR005_Phase_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);

        await PhaseRequests.AssertProblemAsync(await other.GetAsync(PhaseLifecycleRequests.PublishCheckUrl(draft.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await PhaseLifecycleRequests.PublishAsync(other, draft),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await other.GetAsync(PhaseLifecycleRequests.HistoryUrl(draft.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006: bài thiếu video ở 2 buổi → MỘT cảnh báo (vẫn canPublish); coach thêm video
    // trong thư viện → hết cảnh báo; phát hành → bản chụp ở cả 2 buổi nhận video thư viện
    [Fact]
    public async Task BR008_Video_warning_clears_after_library_update_and_publish_fills_snapshots()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var landmine = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Landmine press"));
        var draft = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 3", Today.AddDays(7), weeks: 4, sessionsPerWeek: 2));
        draft = await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Push", null, null, null, null, 0, [SessionExerciseRequests.Row(landmine.Id)]),
            new SessionDraft(null, "Pull", null, null, null, null, 3, [SessionExerciseRequests.Row(landmine.Id)]),
        ]);

        var before = await PhaseLifecycleRequests.CheckAsync(admin, draft.Id);
        var warning = Assert.Single(before.Items, i => i.Code == "exercise_without_video");
        Assert.Equal(("warn", $"{landmine.Name} chưa có video mẫu.", (Guid?)landmine.Id), (warning.Level, warning.Text, warning.ExerciseId));
        Assert.True(before.CanPublish);

        const string video = "https://www.youtube.com/watch?v=landmine01";
        var updated = await ExerciseRequests.UpdateAsync(admin, landmine, c => c with { VideoUrl = video });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.DoesNotContain((await PhaseLifecycleRequests.CheckAsync(admin, draft.Id)).Items, i => i.Code == "exercise_without_video");

        var published = await PhaseLifecycleRequests.PublishOkAsync(admin, await PhaseRequests.GetAsync(admin, draft.Id));
        Assert.All(published.Sessions.SelectMany(s => s.Exercises), row => Assert.Equal(video, row.VideoUrl));
    }

    // @BR-f06a-phat-hanh-vong-doi-009 @BR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-011: xếp 1/2 buổi, thực đơn trống, không chỉ
    // số check-in → ba cảnh báo, vẫn canPublish và phát hành được
    [Fact]
    public async Task BR009_Warnings_do_not_block_publishing()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Goblet squat"));
        var draft = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 3", Today.AddDays(7), weeks: 4, sessionsPerWeek: 2));
        draft = await SessionExerciseRequests.SaveOkAsync(admin, draft,
            [new SessionDraft(null, "Full body", null, null, null, null, 0, [SessionExerciseRequests.Row(exercise.Id)])]);
        draft = await PhaseRequests.SaveOkAsync(admin, draft, c => c with { CheckInMetrics = [] });

        var check = await PhaseLifecycleRequests.CheckAsync(admin, draft.Id);

        Assert.True(check.CanPublish);
        Assert.Contains(check.Items, i => (i.Level, i.Code, i.Text) == ("warn", "sessions_mismatch", "Lịch mới xếp 1/2 buổi mỗi tuần"));
        Assert.Contains(check.Items, i => (i.Level, i.Code) == ("warn", "menu_empty"));
        Assert.Contains(check.Items, i => (i.Level, i.Code) == ("warn", "checkin_none"));
        Assert.Equal("Scheduled", (await PhaseLifecycleRequests.PublishOkAsync(admin, draft)).Status);
    }
}
