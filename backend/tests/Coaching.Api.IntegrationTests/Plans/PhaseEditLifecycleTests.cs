using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using R = Coaching.Api.IntegrationTests.Plans.PhaseEditLifecycleRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseEditLifecycleTests(ApiFactory factory)
{
    private async Task<(HttpClient Admin, StudentDetailDto Student, PhaseDetailDto Phase)> InStateAsync(string status)
    {
        var admin = await factory.AdminClientAsync();
        var (student, ready) = await R.ReadyPhaseAsync(admin);
        if (status != "Draft")
            await R.SetStateAsync(factory, ready.Id, status);
        return (admin, student, await PhaseRequests.GetAsync(admin, ready.Id));
    }

    private static async Task<PhaseDetailDto> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    // ---------- Thu hồi ----------

    // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-007: Đã lên lịch → Nháp, giữ ngày bắt đầu và nội dung, version mới,
    // một dòng lịch sử phase.unscheduled của coach
    [Fact]
    public async Task BR028_Unschedule_returns_a_scheduled_phase_to_draft()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");

        var draft = await OkAsync(await R.UnscheduleAsync(admin, scheduled.Id, scheduled.Version));

        Assert.Equal(("Draft", scheduled.StartDate), (draft.Status, draft.StartDate));
        Assert.NotEqual(scheduled.Version, draft.Version);
        Assert.Equal(R.Content(scheduled), R.Content(await PhaseRequests.GetAsync(admin, scheduled.Id)));
        var row = Assert.Single(await R.HistoryAsync(admin, scheduled.Id));
        Assert.Equal("phase.unscheduled", row.GetProperty("action").GetString());
        Assert.Equal(("Scheduled", "Draft"), (row.GetProperty("from").GetString(), row.GetProperty("to").GetString()));
        Assert.False(row.GetProperty("bySystem").GetBoolean());
    }

    // @BR-f06a-phat-hanh-vong-doi-028: Nháp / Đang chạy / Kết thúc → 409 phase.unschedule_not_scheduled, không đổi gì, không lịch sử
    [Theory]
    [InlineData("Draft")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public async Task BR028_Only_a_scheduled_phase_can_be_unscheduled(string status)
    {
        var (admin, _, phase) = await InStateAsync(status);

        var response = await R.UnscheduleAsync(admin, phase.Id, phase.Version);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.unschedule_not_scheduled");
        Assert.Equal("Chỉ thu hồi được phase đã lên lịch.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(status, (await PhaseRequests.GetAsync(admin, phase.Id)).Status);
        Assert.Empty(await R.HistoryAsync(admin, phase.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-011: thu hồi bắt buộc version lúc mở — thiếu → 400, cũ → 409; phase vẫn Đã lên lịch
    [Fact]
    public async Task ADR011_Unschedule_needs_the_current_version()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ready) = await R.ReadyPhaseAsync(admin);
        await R.SetStateAsync(factory, ready.Id, "Scheduled");

        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(admin, ready.Id, null),
            HttpStatusCode.BadRequest, "phase.version_required");
        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(admin, ready.Id, ready.Version),
            HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, ready.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-009: học viên đã kết thúc coaching → thu hồi 409 phase.student_ended, phase giữ nguyên
    [Fact]
    public async Task ADR009_Unschedule_is_rejected_for_an_ended_student()
    {
        var (admin, student, scheduled) = await InStateAsync("Scheduled");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(admin, scheduled.Id, scheduled.Version),
            HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, scheduled.Id)).Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: coach khác → 404 phase.not_found; học viên → 403; phase giữ nguyên
    [Fact]
    public async Task NFR005_Only_the_owning_coach_can_unschedule()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);

        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(otherCoach, scheduled.Id, scheduled.Version),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await R.UnscheduleAsync(studentClient, scheduled.Id, scheduled.Version)).StatusCode);
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, scheduled.Id)).Status);
    }

    // ---------- Xoá ----------

    // @BR-f06a-phat-hanh-vong-doi-029: phase Đã lên lịch / Đang chạy / Kết thúc không xoá được (409 phase.not_draft), vẫn còn
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public async Task BR029_Published_phases_cannot_be_deleted(string status)
    {
        var (admin, student, phase) = await InStateAsync(status);

        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.Conflict, "phase.not_draft");
        Assert.Contains(await PhaseRequests.ListAsync(admin, student.Id), p => p.Id == phase.Id);
    }

    // @BR-f06a-phat-hanh-vong-doi-029 @BR-f06a-phat-hanh-vong-doi-028: thu hồi về Nháp rồi xoá được
    [Fact]
    public async Task BR029_Unscheduled_phase_can_then_be_deleted()
    {
        var (admin, student, scheduled) = await InStateAsync("Scheduled");
        await OkAsync(await R.UnscheduleAsync(admin, scheduled.Id, scheduled.Version));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(scheduled.Id))).StatusCode);
        Assert.DoesNotContain(await PhaseRequests.ListAsync(admin, student.Id), p => p.Id == scheduled.Id);
    }

    // ---------- Lưu theo trạng thái ----------

    // @BR-f06a-phat-hanh-vong-doi-030 @BR-f06a-phat-hanh-vong-doi-035 @ADR-f06a-phat-hanh-vong-doi-008: đổi bài trong phase Đã lên lịch →
    // lưu được, vẫn Đã lên lịch, một dòng lịch sử phase.scheduled_edited của coach
    [Fact]
    public async Task BR030_BR035_Scheduled_phase_saves_like_a_draft_and_is_audited()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");
        var incline = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Incline bench press"));
        var sessions = R.Drafts(scheduled)
            .Select(s => s.Name == "Push" ? s with { Exercises = [SessionExerciseRequests.Row(incline.Id)] } : s).ToList();

        var saved = await SessionExerciseRequests.SaveOkAsync(admin, scheduled, sessions);

        Assert.Equal(("Scheduled", scheduled.StartDate), (saved.Status, saved.StartDate));
        Assert.Equal(incline.Name, Assert.Single(saved.Sessions.Single(s => s.Name == "Push").Exercises).Name);
        var row = Assert.Single(await R.HistoryAsync(admin, scheduled.Id));
        Assert.Equal("phase.scheduled_edited", row.GetProperty("action").GetString());
        Assert.Equal(("Scheduled", "Scheduled"), (row.GetProperty("from").GetString(), row.GetProperty("to").GetString()));
        Assert.False(row.GetProperty("bySystem").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("actorName").GetString()));
    }

    // @BR-f06a-phat-hanh-vong-doi-035: lưu phase Nháp không ghi lịch sử
    [Fact]
    public async Task BR035_Saving_a_draft_writes_no_history()
    {
        var (admin, _, draft) = await InStateAsync("Draft");

        await PhaseRequests.SaveOkAsync(admin, draft, c => c with { Goal = "Tăng cơ" });

        Assert.Empty(await R.HistoryAsync(admin, draft.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-031: bỏ hết bài của buổi Legs → 400 phase.not_publishable nêu Legs; buổi chưa xếp thứ → nêu buổi đó;
    // phase giữ nội dung cũ, không lịch sử
    [Fact]
    public async Task BR031_Scheduled_save_that_breaks_publish_conditions_is_rejected()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");

        var emptied = await SessionExerciseRequests.SaveAsync(admin, scheduled,
            R.Drafts(scheduled).Select(s => s.Name == "Legs" ? s with { Exercises = [] } : s).ToList());
        await PhaseRequests.AssertProblemAsync(emptied, HttpStatusCode.BadRequest, "phase.not_publishable");
        var issue = Assert.Single(await R.IssuesAsync(emptied));
        Assert.Equal("session_without_exercises", issue.Code);
        Assert.Equal(["Legs"], issue.Sessions);

        var unplaced = await SessionExerciseRequests.SaveAsync(admin, scheduled,
            R.Drafts(scheduled).Select(s => s.Name == "Legs" ? s with { Weekday = null } : s).ToList());
        await PhaseRequests.AssertProblemAsync(unplaced, HttpStatusCode.BadRequest, "phase.not_publishable");
        Assert.Contains(await R.IssuesAsync(unplaced), i => i.Code == "session_unscheduled" && i.Sessions.SequenceEqual(["Legs"]));

        var after = await PhaseRequests.GetAsync(admin, scheduled.Id);
        Assert.Equal((R.Content(scheduled), "Scheduled"), (R.Content(after), after.Status));
        Assert.Empty(await R.HistoryAsync(admin, scheduled.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-031: thêm một bài vào buổi Push của phase Đã lên lịch → lưu được, vẫn Đã lên lịch
    [Fact]
    public async Task BR031_Adding_an_exercise_to_a_scheduled_phase_is_saved()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");
        var fly = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Cable fly"));

        var saved = await SessionExerciseRequests.SaveOkAsync(admin, scheduled, R.Drafts(scheduled)
            .Select(s => s.Name == "Push" ? s with { Exercises = [.. s.Exercises, SessionExerciseRequests.Row(fly.Id)] } : s).ToList());

        Assert.Equal("Scheduled", saved.Status);
        Assert.Equal(2, saved.Sessions.Single(s => s.Name == "Push").Exercises.Count);
    }

    // @BR-f06a-phat-hanh-vong-doi-007 @ADR-f06a-phat-hanh-vong-doi-008: đổi ngày phase Đã lên lịch chồng phase Đã lên lịch khác của
    // chương trình → 409 phase.overlaps, giữ ngày cũ
    [Fact]
    public async Task ADR008_Scheduled_save_may_not_overlap_another_published_phase()
    {
        var admin = await factory.AdminClientAsync();
        var start = R.VietnamToday.AddDays(30);
        var (student, first) = await R.ReadyPhaseAsync(admin, start: start);
        var (_, second) = await R.ReadyPhaseAsync(admin, student, "Phase 4", start.AddDays(60));
        await R.SetStateAsync(factory, first.Id, "Scheduled");
        await R.SetStateAsync(factory, second.Id, "Scheduled");
        var current = await PhaseRequests.GetAsync(admin, second.Id);

        var response = await PhaseRequests.SaveAsync(admin, second.Id, PhaseRequests.SaveCommand(current) with { StartDate = start.AddDays(7) });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal(start.AddDays(60), (await PhaseRequests.GetAsync(admin, second.Id)).StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-008 @BR-f06a-phat-hanh-vong-doi-015: đổi ngày bắt đầu phase Đã lên lịch về hôm nay khi
    // chương trình không có phase chạy → lưu xong là Đang chạy
    [Fact]
    public async Task ADR008_Moving_a_scheduled_phase_to_today_runs_it()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");

        var saved = await OkAsync(await PhaseRequests.SaveAsync(admin, scheduled.Id,
            PhaseRequests.SaveCommand(scheduled) with { StartDate = R.VietnamToday }));

        Assert.Equal(("Running", R.VietnamToday), (saved.Status, saved.StartDate));
        Assert.Equal("Running", (await PhaseRequests.GetAsync(admin, scheduled.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-032: phase Đang chạy — đổi số set hay đổi ngày bắt đầu → 409 phase.not_editable, phase không đổi
    [Fact]
    public async Task BR032_Running_phase_cannot_be_saved()
    {
        var (admin, _, running) = await InStateAsync("Running");
        var sets = R.Drafts(running).Select(s => s.Name == "Push"
            ? s with { Exercises = s.Exercises.Select(e => e with { Sets = 5 }).ToList() } : s).ToList();

        var changedSets = await SessionExerciseRequests.SaveAsync(admin, running, sets);
        var changedStart = await PhaseRequests.SaveAsync(admin, running.Id,
            PhaseRequests.SaveCommand(running) with { StartDate = running.StartDate.AddDays(7) });

        foreach (var response in new[] { changedSets, changedStart })
        {
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.not_editable");
            Assert.Equal("Phase đang chạy chỉ xem được, chưa sửa được.", await PhaseRequests.TitleAsync(response));
        }
        var after = await PhaseRequests.GetAsync(admin, running.Id);
        Assert.Equal((R.Content(running), running.Version), (R.Content(after), after.Version));
    }

    // @BR-f06a-phat-hanh-vong-doi-033: phase Kết thúc — đổi tên → 409 phase.not_editable, giữ tên cũ
    [Fact]
    public async Task BR033_Ended_phase_cannot_be_saved()
    {
        var (admin, _, ended) = await InStateAsync("Ended");

        var response = await PhaseRequests.SaveAsync(admin, ended.Id, PhaseRequests.SaveCommand(ended) with { Name = "Phase 3 sửa" });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.not_editable");
        Assert.Equal("Phase đã kết thúc, không sửa được.", await PhaseRequests.TitleAsync(response));
        Assert.Equal("Phase 3", (await PhaseRequests.GetAsync(admin, ended.Id)).Name);
    }

    // @ADR-f06a-phat-hanh-vong-doi-009 @BR-f06a-phat-hanh-vong-doi-032: khoá theo trạng thái kiểm trước học viên Ended (bảng lỗi
    // tech-design); phase Đã lên lịch của học viên Ended vẫn 409 phase.student_ended như F05a
    [Fact]
    public async Task ADR009_State_lock_is_reported_before_student_ended()
    {
        var (admin, student, running) = await InStateAsync("Running");
        var (_, scheduled) = await R.ReadyPhaseAsync(admin, student, "Phase 4", R.VietnamToday.AddDays(90));
        await R.SetStateAsync(factory, scheduled.Id, "Scheduled");
        scheduled = await PhaseRequests.GetAsync(admin, scheduled.Id);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(admin, running.Id, PhaseRequests.SaveCommand(running)),
            HttpStatusCode.Conflict, "phase.not_editable");
        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(admin, scheduled.Id, PhaseRequests.SaveCommand(scheduled)),
            HttpStatusCode.Conflict, "phase.student_ended");
    }
}
