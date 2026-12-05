using System.Globalization;
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a Task 5 — thu hồi (@BR-f06a-phat-hanh-vong-doi-028), xoá (@BR-f06a-phat-hanh-vong-doi-029), sửa theo trạng thái
/// (@BR-f06a-phat-hanh-vong-doi-030 … @BR-f06a-phat-hanh-vong-doi-033), lịch sử sửa phase Đã lên lịch (@BR-f06a-phat-hanh-vong-doi-035).
/// Given trạng thái phase, "thời điểm hiện tại", "phase … vẫn đã lên lịch / vẫn đang chạy", "lịch sử … không có dòng nào" do Task 1 bind.
/// </summary>
[Binding]
public sealed class PhaseEditLifecycleSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseCloneApi clones,
    PlanExerciseApi plans, PhaseLifecycleApi lifecycle)
{
    private const string Q = @"""([^""]*)""";
    private const string D = @"""(\d\d/\d\d/\d{4})""";

    /// <summary>Nội dung + version của phase ngay trước lệnh When (thu hồi / lưu) — để so "không đổi".</summary>
    private readonly Dictionary<string, (string Content, string Version)> _before = new();

    private static string Content(PhaseDetailDto p) => JsonSerializer.Serialize(new
    {
        p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote,
        Sessions = p.Sessions.OrderBy(s => s.Position).Select(s => new
        {
            s.Name, s.Weekday,
            Exercises = s.Exercises.OrderBy(e => e.Position).Select(e => new { e.ExerciseId, e.Name, e.Sets, e.Reps, e.Rir, e.RestSeconds }),
        }),
    });

    private async Task RememberAsync(string phaseName)
    {
        var p = await phases.GetAsync(phaseName);
        _before[phaseName] = (Content(p), p.Version);
    }

    /// <summary>PUT phase với buổi giữ nguyên (Id, thứ) và dòng bài do <paramref name="rowsOf"/> quyết định. Ghi ctx.LastResponse.</summary>
    private async Task SaveRowsAsync(string phaseName, Func<PhaseSessionDto, IEnumerable<SessionExerciseDraft>> rowsOf)
    {
        await RememberAsync(phaseName);
        var current = await phases.GetAsync(phaseName);
        await phases.TrySaveAsync(phaseName, c => c with { Sessions = PlanExerciseApi.Drafts(current, rowsOf) }, current);
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }

    // ---------- Thu hồi ----------

    // @BR-f06a-phat-hanh-vong-doi-028
    [When("^coach thu hồi phase " + Q + "$")]
    public async Task Unschedule(string phaseName)
    {
        await RememberAsync(phaseName);
        await lifecycle.TryUnscheduleAsync(phaseName);
    }

    // @BR-f06a-phat-hanh-vong-doi-029
    [Given("^coach đã thu hồi phase " + Q + "$")]
    public async Task Unscheduled(string phaseName)
    {
        var response = await lifecycle.TryUnscheduleAsync(phaseName);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06a-phat-hanh-vong-doi-028: Nháp, giữ ngày bắt đầu, nội dung như ngay trước khi thu hồi
    [Then("^phase " + Q + " là nháp, bắt đầu " + D + ", nội dung không đổi$")]
    public async Task IsDraftUnchanged(string phaseName, string date)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        var p = await phases.GetAsync(phaseName);
        Assert.Equal(("Draft", StepText.ParseDate(date)), (p.Status, p.StartDate));
        Assert.Equal(_before[phaseName].Content, Content(p));
    }

    // @BR-f06a-phat-hanh-vong-doi-028
    [Then("^việc thu hồi bị từ chối vì phase không ở trạng thái đã lên lịch$")]
    public Task UnscheduleRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.unschedule_not_scheduled");

    // ---------- Xoá ----------

    // @BR-f06a-phat-hanh-vong-doi-029
    [Then("^việc xoá bị từ chối vì phase đã phát hành$")]
    public Task DeleteRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.not_draft");

    // @BR-f06a-phat-hanh-vong-doi-029
    [Then("^phase " + Q + " vẫn còn trong chương trình$")]
    public async Task StillInProgram(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, await phases.GetStatusAsync(phaseName));
        Assert.Contains(await phases.ListAsync(phases.Student), p => p.Id == phases.IdOf(phaseName));
    }

    // @BR-f06a-phat-hanh-vong-doi-029
    [Then("^phase " + Q + " không còn trong chương trình$")]
    public async Task NoLongerInProgram(string phaseName)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        Assert.DoesNotContain(await phases.ListAsync(phases.Student), p => p.Name == phaseName);
        Assert.Equal(HttpStatusCode.NotFound, await phases.GetStatusAsync(phaseName));
    }

    // ---------- Sửa phase Đã lên lịch ----------

    // @BR-f06a-phat-hanh-vong-doi-030: phase Đã lên lịch dựng sẵn (đủ buổi — Push có "Bench press") và buổi đó phải có bài đã nêu
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + D + " có bài " + Q + " trong buổi " + Q + "$")]
    public async Task ScheduledWithExercise(string fullName, string phaseName, string date, string exercise, string session)
    {
        await lifecycle.SeedScheduledAsync(fullName, phaseName, StepText.ParseDate(date));
        Assert.Contains(PlanExerciseApi.Rows(await phases.GetAsync(phaseName), session), row => row.Name == exercise);
    }

    // @BR-f06a-phat-hanh-vong-doi-030: dòng bài <replaced> đổi thành bài mới <replacement> (dòng mới — server chụp bản thư viện)
    [When("^coach lưu phase " + Q + " với bài " + Q + " thay cho " + Q + "$")]
    public async Task SaveSwap(string phaseName, string replacement, string replaced)
    {
        var replacementId = await plans.EnsureExerciseAsync(replacement);
        await SaveRowsAsync(phaseName, s => PlanExerciseApi.Ordered(s)
            .Select(row => row.Name == replaced ? PlanExerciseApi.NewRow(replacementId) : PlanExerciseApi.Keep(row)));
    }

    // @BR-f06a-phat-hanh-vong-doi-030
    [Then("^buổi " + Q + " của phase đó có bài " + Q + "$")]
    public async Task SessionHasExercise(string session, string exercise) =>
        Assert.Contains(PlanExerciseApi.Rows(await phases.GetAsync(phases.Phase), session), row => row.Name == exercise);

    // @BR-f06a-phat-hanh-vong-doi-031
    [When("^coach lưu phase " + Q + " với buổi " + Q + " không còn bài nào$")]
    public Task SaveEmptySession(string phaseName, string session) =>
        SaveRowsAsync(phaseName, s => s.Name == session
            ? Enumerable.Empty<SessionExerciseDraft>()
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));

    // @BR-f06a-phat-hanh-vong-doi-031 @BR-f06a-phat-hanh-vong-doi-035: thêm bài "Cable fly" vào cuối buổi
    [When("^coach lưu phase " + Q + " với thêm một bài vào buổi " + Q + "$")]
    public async Task SaveAppend(string phaseName, string session)
    {
        var fly = await plans.EnsureExerciseAsync("Cable fly");
        await SaveRowsAsync(phaseName, s => s.Name == session
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(fly))
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
    }

    // @BR-f06a-phat-hanh-vong-doi-031: 400 phase.not_publishable, issues nêu đúng buổi thiếu bài
    [Then("^việc lưu bị từ chối, nêu buổi thiếu bài " + Q + "$")]
    public async Task RejectedMissingExercises(string session)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.not_publishable");
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        var issue = json.RootElement.GetProperty("issues").EnumerateArray()
            .Single(i => i.GetProperty("code").GetString() == "session_without_exercises");
        Assert.Equal([session], issue.GetProperty("sessions").EnumerateArray().Select(s => s.GetString()!).ToArray());
    }

    // @BR-f06a-phat-hanh-vong-doi-031 @BR-f06a-phat-hanh-vong-doi-032: nội dung và version như ngay trước lần lưu bị từ chối
    [Then("^phase " + Q + " giữ nội dung cũ$")]
    [Then("^phase " + Q + " không đổi$")]
    public async Task KeepsContent(string phaseName)
    {
        var p = await phases.GetAsync(phaseName);
        Assert.Equal(_before[phaseName], (Content(p), p.Version));
    }

    // @BR-f06a-phat-hanh-vong-doi-031
    [Then("^phase " + Q + " được lưu và vẫn đã lên lịch$")]
    public async Task SavedStillScheduled(string phaseName)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        Assert.Equal("Scheduled", (await phases.GetAsync(phaseName)).Status);
    }

    // ---------- Phase Đang chạy / Kết thúc ----------

    // @BR-f06a-phat-hanh-vong-doi-032: đổi số set của dòng bài đầu tiên (buổi đầu tiên có bài)
    [When("^coach lưu phase " + Q + " với số set của một bài thay đổi$")]
    public async Task SaveSets(string phaseName)
    {
        var changed = false;
        await SaveRowsAsync(phaseName, s => PlanExerciseApi.Ordered(s).Select(row =>
        {
            var draft = PlanExerciseApi.Keep(row);
            if (changed)
                return draft;
            changed = true;
            return draft with { Sets = row.Sets >= 6 ? row.Sets - 1 : row.Sets + 1 };
        }));
    }

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-015 (BR-015 dùng lại: đổi ngày phase Đã lên lịch về hôm nay → chạy)
    [When("^coach đổi ngày bắt đầu của phase " + Q + " thành " + D + "$")]
    public async Task ChangeStart(string phaseName, string date)
    {
        await RememberAsync(phaseName);
        await phases.TrySaveAsync(phaseName, c => c with { StartDate = StepText.ParseDate(date) });
    }

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: 409 phase.not_editable, câu chữ theo trạng thái
    [Then("^việc lưu bị từ chối vì phase (đang chạy|đã kết thúc)$")]
    public async Task SaveRejectedLocked(string state)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.not_editable");
        Assert.Equal(state == "đang chạy" ? "Phase đang chạy chỉ xem được, chưa sửa được." : "Phase đã kết thúc, không sửa được.",
            await TitleAsync(ctx.LastResponse!));
    }

    // @BR-f06a-phat-hanh-vong-doi-032
    [Then("^phase " + Q + " vẫn bắt đầu " + D + "$")]
    public async Task StillStarts(string phaseName, string date) =>
        Assert.Equal(StepText.ParseDate(date), (await phases.GetAsync(phaseName)).StartDate);

    // @BR-f06a-phat-hanh-vong-doi-033
    [When("^coach lưu phase " + Q + " với tên mới " + Q + "$")]
    public async Task SaveName(string phaseName, string newName)
    {
        await RememberAsync(phaseName);
        await phases.TrySaveAsync(phaseName, c => c with { Name = newName });
    }

    // @BR-f06a-phat-hanh-vong-doi-033: lưu bị từ chối nên Id vẫn theo tên cũ
    [Then("^phase " + Q + " giữ tên cũ$")]
    public async Task KeepsName(string phaseName) => Assert.Equal(phaseName, (await phases.GetAsync(phaseName)).Name);

    // @BR-f06a-phat-hanh-vong-doi-033: học viên đích của nhân bản (không đổi "học viên đó" của scenario)
    [Given("^coach có học viên " + Q + "$")]
    public Task HasStudent(string fullName) => students.EnsureAsync(fullName);

    // @BR-f06a-phat-hanh-vong-doi-033 @ADR-f05c-nhan-ban-phase-003: nhân bản qua PhaseCloneApi (ghi ctx.LastResponse, nhớ bản nhân bản)
    [When("^coach nhân bản phase " + Q + " cho học viên " + Q + " với ngày bắt đầu " + D + "$")]
    public Task CloneTo(string sourcePhase, string targetStudent, string date) =>
        clones.TryCloneAsync(sourcePhase, targetStudent, StepText.ParseDate(date));

    // @BR-f06a-phat-hanh-vong-doi-033
    [Then("^học viên " + Q + " có thêm phase nháp " + Q + "$")]
    public async Task HasNewDraft(string targetStudent, string phaseName)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.Created, await ctx.LastResponse.Content.ReadAsStringAsync());
        var clone = await clones.CloneOfAsync(targetStudent);
        Assert.Equal((phaseName, "Draft"), (clone.Name, clone.Status));
        Assert.Equal(clones.CountsBefore[targetStudent] + 1, (await phases.ListAsync(targetStudent)).Count);
    }

    // @BR-f06a-phat-hanh-vong-doi-033: nguồn (theo học viên, vì bản nhân bản trùng tên) vẫn Kết thúc
    [Then("^phase " + Q + " của học viên " + Q + " vẫn đã kết thúc$")]
    public async Task StillEndedOf(string phaseName, string fullName) =>
        Assert.Equal("Ended", (await phases.ListAsync(fullName)).Single(p => p.Name == phaseName).Status);

    // ---------- Lịch sử sửa phase Đã lên lịch ----------

    // @BR-f06a-phat-hanh-vong-doi-035: đúng một dòng phase.scheduled_edited của coach, thời điểm theo giờ Việt Nam
    [Then("^lịch sử của phase " + Q + @" có thêm một dòng ""sửa phase đã lên lịch"" do coach " + Q + @" lúc ""(\d\d/\d\d/\d{4} \d\d:\d\d)""$")]
    public async Task HistoryHasScheduledEdit(string phaseName, string coach, string at)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        var edit = Assert.Single(await lifecycle.HistoryAsync(phaseName), r => r.Action == PhaseAudit.ScheduledEdited);
        Assert.Equal((false, coach), (edit.BySystem, edit.ActorName));
        Assert.Equal(at, edit.OccurredAt.ToOffset(StepText.VietnamOffset).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
    }
}
