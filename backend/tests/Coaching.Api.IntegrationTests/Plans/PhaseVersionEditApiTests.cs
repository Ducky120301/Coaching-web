using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionEditApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    /// <summary>Đưa ngày hiệu lực của bản chờ về hôm nay bằng DB (mô phỏng đã qua 00:00 giờ VN của ngày hiệu lực).</summary>
    private async Task MakeDueAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [PhaseVersions] SET [EffectiveDate] = {Today.ToDateTime(TimeOnly.MinValue)} WHERE [PhaseId] = {phaseId} AND [Status] = 'Pending'");
    }

    // @BR-f06b-phien-ban-giao-an-013: sửa bản chờ → 200, nội dung 5 set, hiệu lực mới
    [Fact]
    public async Task BR013_Updating_a_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2);

        var response = await PhaseVersionRequests.UpdateAsync(admin, phase, v2, Today.AddDays(4), "vai trái mỏi",
            PhaseVersionRequests.WithSets(detail.Phase, 5));

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2);
        Assert.Equal((Today.AddDays(4), 5), (updated.Version.EffectiveDate, updated.Phase.Sessions[0].Exercises[0].Sets));
    }

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-020: huỷ → Đã huỷ, ngày đó dùng Bản 1, lịch sử có dòng huỷ với số bản / ngày / lý do
    [Fact]
    public async Task BR014_Cancelling_a_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        Assert.Equal(HttpStatusCode.OK, (await PhaseVersionRequests.CancelAsync(admin, phase, v2)).StatusCode);

        Assert.Equal(PhaseVersionStatuses.Cancelled, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        Assert.Equal(1, (await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(2))).VersionNumber);
        var row = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Last();
        Assert.Equal((PhaseAudit.VersionCancelled, 2, Today.AddDays(2), "vai trái mỏi", false),
            (row.Action, row.VersionNumber, row.EffectiveDate, row.Reason, row.BySystem));
    }

    // @BR-f06b-phien-ban-giao-an-015: bản đang áp dụng / Bản 1 → 409 phase.version_locked
    [Fact]
    public async Task BR015_Versions_in_effect_cannot_be_changed()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var v1 = (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Id;

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CancelAsync(admin, phase, v1), HttpStatusCode.Conflict,
            "phase.version_locked");
        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.UpdateAsync(admin, phase, v1, Today, "x",
            PhaseVersionRequests.WithSets(phase, 5)), HttpStatusCode.Conflict, "phase.version_locked");
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: qua 00:00 ngày hiệu lực → mở phase áp dụng bản đó (Hệ thống ghi lịch sử)
    [Fact]
    public async Task ADR003_A_due_version_is_applied_when_the_phase_is_read()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);

        var opened = await PhaseRequests.GetAsync(admin, phase.Id);

        Assert.Equal(4, opened.Sessions[0].Exercises[0].Sets);
        Assert.Equal(PhaseVersionStatuses.Applied, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        var row = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Last();
        Assert.Equal((PhaseAudit.VersionApplied, true, 2), (row.Action, row.BySystem, row.VersionNumber));
    }

    // @ADR-f06b-phien-ban-giao-an-003: worker 15 phút áp dụng bản tới hạn (không cần ai mở phase)
    [Fact]
    public async Task ADR003_The_worker_applies_due_versions()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);

        Assert.True(await factory.Services.GetRequiredService<PhaseActivationWorker>().RunOnceAsync() >= 1);

        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseVersions] WHERE [Id] = {v2} AND [Status] = 'Applied'"));
    }

    // @BR-f06b-phien-ban-giao-an-016: kết thúc phase khi còn bản chờ → bản đó "chưa áp dụng", phase giữ nội dung Bản 1
    [Fact]
    public async Task BR016_Ending_a_phase_leaves_its_pending_version_not_applied()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var response = await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end", new { version = phase.Version, conclusion = "Hoàn thành phase" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PhaseVersionStatuses.NotApplied, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        Assert.Equal(3, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
    }

    // @BR-f06b-phien-ban-giao-an-020: tạo phiên bản → dòng lịch sử có người thực hiện, thời điểm, số bản, ngày hiệu lực, lý do
    [Fact]
    public async Task BR020_Creating_a_version_writes_a_history_line()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var row = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Single(r => r.Action == PhaseAudit.VersionCreated);

        Assert.Equal((2, Today.AddDays(2), "vai trái mỏi", false, "Tạo phiên bản"),
            (row.VersionNumber, row.EffectiveDate, row.Reason, row.BySystem, row.Label));
        Assert.False(string.IsNullOrEmpty(row.ActorName));
        Assert.Equal(TimeSpan.FromHours(7), row.OccurredAt.Offset);
    }

    // NFR-f06b-phien-ban-giao-an-002: hai lần tạo bản chờ cùng lúc (cùng version) → một 201, một 409; đúng một bản chờ
    [Fact]
    public async Task NFR002_Two_concurrent_creates_leave_one_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var content = PhaseVersionRequests.WithSets(phase, 4);

        var statuses = await Task.WhenAll(
            PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(2), "a", content),
            PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(3), "b", content));

        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, statuses.Select(r => r.StatusCode).Order());
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseVersions] WHERE [PhaseId] = {phase.Id} AND [Status] = 'Pending'"));
    }

    // NFR-f06b-phien-ban-giao-an-002: sửa và huỷ cùng một bản chờ cùng lúc (cùng version) → một thành công, một 409; không ghi đè lẫn nhau
    [Fact]
    public async Task NFR002_Concurrent_update_and_cancel_of_a_pending_version_let_one_win()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var responses = await Task.WhenAll(
            PhaseVersionRequests.UpdateAsync(admin, phase, v2, Today.AddDays(3), "đổi ngày", PhaseVersionRequests.WithSets(phase, 5)),
            PhaseVersionRequests.CancelAsync(admin, phase, v2));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        var version = (await PhaseVersionRequests.ListAsync(admin, phase.Id)).Single(v => v.Id == v2);
        Assert.Equal(responses[1].IsSuccessStatusCode ? PhaseVersionStatuses.Cancelled : PhaseVersionStatuses.Pending, version.Status);
    }

    /// <summary>Phase Đang chạy từ hôm nay − 3 với 2 buổi (Push: bài A, B; Pull: bài C), thứ khác nhau; Bản 2 (tạo hôm nay + 2) đổi chỗ thứ của hai buổi, chuyển bài B sang Pull.</summary>
    private async Task<(PhaseDetailDto Phase, PhaseVersionDetailDto V2)> RunningWithSwapPendingAsync(HttpClient admin)
    {
        var start = Today.AddDays(-3);
        var student = await StudentRequests.CreateAsync(admin, "Học viên Hoán đổi");
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase hoán đổi", start, 2, 2));
        var a = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bench"));
        var b = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Fly"));
        var c = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Row"));
        var first = PhaseSession.WeekdayOf(start);
        var saved = await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Push", null, null, null, null, first,
                [SessionExerciseRequests.Row(a.Id, 3), SessionExerciseRequests.Row(b.Id, 3)]),
            new SessionDraft(null, "Pull", null, null, null, null, (first + 1) % 7, [SessionExerciseRequests.Row(c.Id, 3)]),
        ]);
        var running = await PhaseLifecycleRequests.PublishOkAsync(admin, saved);

        var drafts = SessionExerciseRequests.Drafts(running);
        var push = drafts.Single(s => s.Name == "Push");
        var pull = drafts.Single(s => s.Name == "Pull");
        var swapped = new List<SessionDraft>
        {
            push with { Weekday = pull.Weekday, Exercises = [push.Exercises[0]] },
            pull with { Weekday = push.Weekday, Exercises = [.. pull.Exercises, push.Exercises[1]] },
        };
        var response = await PhaseVersionRequests.CreateAsync(admin, running, Today.AddDays(2), "đổi lịch tập",
            PhaseRequests.SaveCommand(running) with { Sessions = swapped });
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var v2 = (await PhaseVersionRequests.ListAsync(admin, running.Id))[0].Id;
        return (await PhaseRequests.GetAsync(admin, running.Id), await PhaseVersionRequests.DetailAsync(admin, running.Id, v2));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-012: bản chờ đã tới hạn mà chưa áp dụng → cổng áp dụng TRƯỚC khi tạo bản mới
    // (lần lưu riêng — UPDATE bản cũ chạy trước INSERT bản chờ mới trên SQL thật, UX_PhaseVersions_PhaseId_Pending); không 409, đúng một bản chờ
    [Fact]
    public async Task ADR003_A_due_pending_version_is_applied_before_a_new_one_is_created()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);
        var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2);

        var response = await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(4), "chỉnh thêm",
            PhaseVersionRequests.WithSets(detail.Phase, 5));

        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var versions = await PhaseVersionRequests.ListAsync(admin, phase.Id);
        Assert.Equal(new[] { (3, PhaseVersionStatuses.Pending), (2, PhaseVersionStatuses.Applied), (1, PhaseVersionStatuses.Superseded) },
            versions.Select(v => (v.Number, v.Status)));
        Assert.Equal(4, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseVersions] WHERE [PhaseId] = {phase.Id} AND [Status] = 'Pending'"));
        var applied = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Single(r => r.Action == PhaseAudit.VersionApplied);
        Assert.Equal((true, 2), (applied.BySystem, applied.VersionNumber));
    }

    // @ADR-f06b-phien-ban-giao-an-003: bản tới hạn đổi chỗ thứ của hai buổi + chuyển bài giữa các buổi, áp dụng qua cổng, rồi tạo bản mới trong CÙNG
    // request — ApplyContent và WeekdaySlots chạy cùng nhau trên SQL thật
    [Fact]
    public async Task ADR003_A_due_version_swapping_weekdays_and_moving_an_exercise_applies_then_a_new_version_is_created()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await RunningWithSwapPendingAsync(admin);
        var before = phase.Sessions.ToDictionary(s => s.Name, s => s.Weekday);
        await MakeDueAsync(phase.Id);

        var response = await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(4), "chỉnh thêm",
            PhaseVersionRequests.WithSets(v2.Phase, 5));

        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var after = await PhaseRequests.GetAsync(admin, phase.Id);
        var push = after.Sessions.Single(s => s.Name == "Push");
        var pull = after.Sessions.Single(s => s.Name == "Pull");
        Assert.Equal((before["Pull"], before["Push"]), (push.Weekday, pull.Weekday));
        Assert.Equal((1, 2), (push.Exercises.Count, pull.Exercises.Count));
        Assert.Equal(new[] { (3, PhaseVersionStatuses.Pending), (2, PhaseVersionStatuses.Applied) },
            (await PhaseVersionRequests.ListAsync(admin, phase.Id)).Take(2).Select(v => (v.Number, v.Status)));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-015: huỷ bản đã tới hạn mà chưa áp dụng → 409 phase.version_locked; đọc lại thấy đã áp dụng
    [Fact]
    public async Task ADR003_Cancelling_a_due_version_is_locked_and_the_version_is_applied()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CancelAsync(admin, phase, v2), HttpStatusCode.Conflict,
            "phase.version_locked");

        Assert.Equal(PhaseVersionStatuses.Applied, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        Assert.Equal(4, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-016: kết thúc khi bản chờ đã tới hạn → áp dụng trước (Hệ thống), rồi mới kết thúc;
    // phase giữ nội dung bản đó
    [Fact]
    public async Task ADR003_Ending_a_phase_applies_a_due_version_first()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);

        var response = await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end", new { version = phase.Version, conclusion = "Hoàn thành phase" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseVersions] WHERE [Id] = {v2} AND [Status] = 'Applied'"));
        var ended = await PhaseRequests.GetAsync(admin, phase.Id);
        Assert.Equal(("Ended", 4), (ended.Status, ended.Sessions[0].Exercises[0].Sets));
        var applied = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Single(r => r.Action == PhaseAudit.VersionApplied);
        Assert.True(applied.BySystem);
    }

    // NFR-f06b-phien-ban-giao-an-003: sửa / huỷ / đọc bản chờ — coach khác → 404 (coi như phase không tồn tại), học viên → 403; phase và phiên bản không đổi
    [Fact]
    public async Task NFR003_Only_the_owning_coach_edits_or_cancels_a_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await ExerciseRequests.StudentClientAsync(factory);
        var before = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2);

        foreach (var (client, expected) in new[] { (otherCoach, HttpStatusCode.NotFound), (student, HttpStatusCode.Forbidden) })
        {
            Assert.Equal(expected, (await PhaseVersionRequests.UpdateAsync(client, phase, v2, Today.AddDays(3), "chiếm quyền",
                PhaseVersionRequests.WithSets(phase, 9))).StatusCode);
            Assert.Equal(expected, (await PhaseVersionRequests.CancelAsync(client, phase, v2)).StatusCode);
            Assert.Equal(expected, (await client.GetAsync(PhaseVersionRequests.VersionUrl(phase.Id, v2))).StatusCode);
            Assert.Equal(expected, (await client.GetAsync(PhaseVersionRequests.ContentUrl(phase.Id, Today))).StatusCode);
        }

        var after = await PhaseRequests.GetAsync(admin, phase.Id);
        var versions = await PhaseVersionRequests.ListAsync(admin, phase.Id);
        Assert.Equal(phase.Version, after.Version);
        Assert.Equal(2, versions.Count);
        Assert.Equal(("pending", Today.AddDays(2), "vai trái mỏi"), (versions[0].Status, versions[0].EffectiveDate, versions[0].Reason));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2)));
    }
}
