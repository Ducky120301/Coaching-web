using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Plans;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F12 Task 6 — nhật ký buổi tập phía học viên: dựng nội dung buổi, xem nhật ký theo ngày, trạng thái "Chưa ghi", cô lập ghi chú nội bộ
/// (@BR-f12-nhat-ky-checkin-017, NFR-f12-nhat-ky-checkin-002). @ADR-f12-nhat-ky-checkin-004.
/// </summary>
[Binding]
public sealed class SessionLogSteps(AcceptanceContext ctx, MyPlanApi myPlan, MyTrackingApi tracking, PhaseApi phases, PhaseSessionApi sessionApi,
    PlanExerciseApi planExercises, PhaseStateSeeder seeder, StudentApi students, TrackingSeeder trackingSeeder, MyReviewApi reviews)
{
    private const string Q = @"""([^""]*)""";

    private const string Feature = "Nhật ký buổi tập và check-in ngày của học viên";

    /// <summary>Phản hồi của lệnh đổi trạng thái buổi chưa được bước "bị từ chối" kiểm — bước sau đó phải thấy nó thành công.</summary>
    private HttpResponseMessage? _uncheckedStatus;

    private bool _statusJustSent;

    /// <summary>Bài thứ 2…5 của buổi dựng ở Background (sau bài đầu do scenario nêu).</summary>
    private static readonly string[] MoreExercises =
        ["Machine shoulder press", "Cable lateral raise", "Pec deck", "Overhead cable triceps extension"];

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    /// <summary>"Chưa ghi" / "Lưu dở" / "Hoàn thành" / "Bỏ buổi" ↔ mã trạng thái API.</summary>
    internal static string StatusCode(string text) => text switch
    {
        "Chưa ghi" => "NotStarted",
        "Lưu dở" => "Draft",
        "Hoàn thành" => "Completed",
        "Bỏ buổi" => "Skipped",
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, "Trạng thái buổi không có trong living doc."),
    };

    // ---------- Given: nội dung buổi ----------

    /// <summary>
    /// Sửa nội dung buổi của phase đã dựng cho "học viên đó": đưa phase về Nháp (ghi DB, như OriginalMenuAndRevisionAsync), lưu buổi qua API coach ở ngày
    /// an toàn rồi trả về Đang chạy đúng ngày bắt đầu cũ — không tạo phiên bản.
    /// </summary>
    [Given("^buổi " + Q + @" của phase đó có (\d+) bài, bài đầu là " + Q + @" (\d+) set (\d+)–(\d+) reps$")]
    public async Task SessionHasExercises(string session, int count, string first, int sets, int repsFrom, int repsTo)
    {
        Assert.InRange(count, 1, MoreExercises.Length + 1);
        var rows = new List<SessionExerciseDraft>
        {
            PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(first), sets, $"{repsFrom}-{repsTo}"),
        };
        foreach (var name in MoreExercises.Take(count - 1))
            rows.Add(PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(name)));

        await EditSessionsAsync(detail => Task.FromResult(
            PlanExerciseApi.Drafts(detail, s => s.Name == session ? rows : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep))));
    }

    // NFR-f12-nhat-ky-checkin-002: phiên bản 2 (hiệu lực sau hôm nay) có lý do sửa + người sửa — học viên không bao giờ thấy
    [Given("^phase " + Q + " có Bản 2 với lý do sửa " + Q + "$")]
    public Task SecondVersionWithReason(string phase, string reason) =>
        myPlan.CreateVersionAsync(phases.IdOf(phase), myPlan.Today.AddDays(7), content => content with { Goal = "Mục tiêu bản 2" }, reason);

    // ---------- When ----------

    // @ADR-f12-nhat-ky-checkin-004
    [When("^học viên xem nhật ký buổi " + Q + " ngày " + Q + "$")]
    public async Task ViewLog(string session, string date)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
    }

    // ---------- Then ----------

    // @BR-f12-nhat-ky-checkin-017: buổi dự kiến chưa có nhật ký ở trạng thái Chưa ghi
    [Then("^buổi " + Q + " ngày " + Q + " ở trạng thái " + Q + "$")]
    public async Task SessionIsInStatus(string session, string date, string status)
    {
        var log = tracking.LastLog ?? await tracking.SessionLogAsync(Date(date));
        Assert.Equal((Date(date), session, StatusCode(status)), (log.Date, log.SessionName, log.Status));
    }

    // NFR-f12-nhat-ky-checkin-002 @ADR-f12-nhat-ky-checkin-008: mọi body học viên nhận — so trên chuỗi đã giải mã
    [Then("^dữ liệu học viên nhận không chứa " + Q + ", " + Q + " hay người sửa phiên bản$")]
    public void NoInternalNotes(string first, string second)
    {
        var strings = myPlan.Received.SelectMany(MyPlanApi.Strings).ToList();
        Assert.Contains(phases.Phase, strings); // đối chứng: đã nhận nội dung phase
        foreach (var hidden in new[] { first, second, AcceptanceContext.AdminName })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "updatedBy", "nextPhaseNote", "internalNote" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }

    // ======================= Task 7 — ghi / xoá set =======================

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private static readonly IReadOnlyDictionary<string, (HttpStatusCode Status, string Code)> Reasons =
        new Dictionary<string, (HttpStatusCode, string)>
        {
            ["phase không đang chạy"] = (HttpStatusCode.Conflict, "training_log.phase_not_running"),
            ["đã kết thúc coaching"] = (HttpStatusCode.Conflict, "training_log.coaching_ended"),
            ["kg không hợp lệ"] = (HttpStatusCode.BadRequest, "set_log.kg_invalid"),
            ["reps không hợp lệ"] = (HttpStatusCode.BadRequest, "set_log.reps_invalid"),
            ["set phải có reps"] = (HttpStatusCode.BadRequest, "set_log.reps_required"),
            ["mỗi bài tối đa 10 set"] = (HttpStatusCode.BadRequest, "set_log.too_many"),
            ["bài không có trong buổi"] = (HttpStatusCode.NotFound, "training_log.exercise_not_found"),
            ["buổi chưa có set nào"] = (HttpStatusCode.Conflict, "session_log.no_sets"),
        };

    // @BR-f09-review-tuan-004 @BR-f09-review-tuan-010 @BR-f09-review-tuan-012 @BR-f09-review-tuan-017 @BR-f09-review-tuan-020 (tech-design F09 §3)
    private static (HttpStatusCode Status, string Code) ReviewReason(string reason) =>
        Regex.IsMatch(reason, @"^tuần \d+ chưa tới ngày cuối$") ? (HttpStatusCode.Conflict, "review.week_not_ended")
        : Regex.IsMatch(reason, @"^review tuần \d+ đã được phản hồi$") ? (HttpStatusCode.Conflict, "review.already_responded")
        : reason switch
        {
            "chưa chọn mức stress" => (HttpStatusCode.BadRequest, "review.stress_required"),
            "link không phải Google Drive" => (HttpStatusCode.BadRequest, "review.link_invalid"),
            "đã kết thúc coaching" => (HttpStatusCode.Conflict, "review.coaching_ended"),
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Lý do không thuộc review tuần."),
        };

    private Guid MeId => students.Ids[myPlan.Me];

    private static decimal Num(string text) => decimal.Parse(text, NumberStyles.Number, Vi);

    /// <summary>"26 kg × 10 reps" · "15 reps không có kg" · "26 kg không có reps" (kg dấu phẩy; reps có thể thập phân để thử lỗi dữ liệu).</summary>
    private static (decimal? Kg, decimal? Reps) ParseSet(string text)
    {
        if (Regex.Match(text, @"^(\S+) kg × (\S+) reps$") is { Success: true } both)
            return (Num(both.Groups[1].Value), Num(both.Groups[2].Value));
        if (Regex.Match(text, @"^(\S+) reps không có kg$") is { Success: true } noKg)
            return (null, Num(noKg.Groups[1].Value));
        if (Regex.Match(text, @"^(\S+) kg không có reps$") is { Success: true } noReps)
            return (Num(noReps.Groups[1].Value), null);
        throw new ArgumentOutOfRangeException(nameof(text), text, "Set không đúng mẫu trong living doc.");
    }

    /// <summary>"26 kg × 10, 26 kg × 9" · "15 reps không có kg" — thứ tự là số set 1, 2, 3…</summary>
    private static IReadOnlyList<(decimal? Kg, decimal? Reps)> ParseSets(string text) =>
        text.Split(", ").Select(item => ParseSet(item.Contains(" × ", StringComparison.Ordinal) ? item + " reps" : item)).ToList();

    private static string VolumeText(decimal kg) => $"{kg.ToString("0.##", CultureInfo.InvariantCulture)} kg";

    /// <summary>
    /// Đưa phase hiện tại về Nháp (ghi DB), lưu lại các buổi do <paramref name="drafts"/> dựng qua API coach ở ngày an toàn rồi trả về Đang chạy đúng ngày
    /// bắt đầu cũ — không tạo phiên bản.
    /// </summary>
    private async Task EditSessionsAsync(Func<PhaseDetailDto, Task<IReadOnlyList<SessionDraft>>> drafts)
    {
        var phaseId = phases.IdOf(phases.Phase);
        DateOnly start;
        await using (var scope = ctx.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Phases.Where(p => p.Id == phaseId).Select(p => new { p.StartDate, p.Status }).SingleAsync();
            Assert.Equal(PhaseStatus.Running, row.Status);
            start = row.StartDate;
            await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Draft));
        }
        await seeder.SetStartAsync(phaseId, PhaseLifecycleApi.SafeStart);
        var detail = await sessionApi.GetAsync(phaseId);
        var response = await sessionApi.TrySaveAsync(detail, await drafts(detail));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await seeder.RunningAsync(phaseId, start);
    }

    private async Task<int> LogCountAsync(Guid studentId, DateOnly date)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SessionLogs.CountAsync(l => l.StudentId == studentId && l.Date == date);
    }

    private async Task<MyLogExerciseDto> ExerciseOnAsync(string exercise, string date) =>
        (await tracking.SessionLogAsync(Date(date))).Exercises.Single(e => e.Name == exercise);

    private MySessionLogDto ViewedLog => tracking.LastLog ?? throw new InvalidOperationException("Scenario chưa xem nhật ký.");

    // ---------- Given: nội dung buổi / phase ----------

    // @BR-f12-nhat-ky-checkin-014 @BR-f12-nhat-ky-checkin-025: Background đã dựng đủ 5 bài (bài thứ 4 là Pec deck) — Given chỉ kiểm lại
    [Given("^buổi " + Q + " của phase đó có bài thứ 4 là " + Q + "$")]
    public async Task SessionFourthExercise(string session, string exercise)
    {
        var detail = await sessionApi.GetAsync(phases.IdOf(phases.Phase));
        Assert.Equal(exercise, PlanExerciseApi.Rows(detail, session)[3].Name);
    }

    // thêm bài vào cuối buổi — dùng cho Chống đẩy (không tạ) và Lat pulldown (buổi Pull)
    [Given("^buổi " + Q + " của phase đó có bài " + Q + "$")]
    public async Task SessionHasExercise(string session, string exercise)
    {
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        await EditSessionsAsync(detail => Task.FromResult(PlanExerciseApi.Drafts(detail, s => s.Name != session
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep)
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(exerciseId)))));
    }

    // @BR-f12-nhat-ky-checkin-003 @BR-f12-nhat-ky-checkin-004: phase Đang chạy → Đã kết thúc ngày nêu (ghi DB như PhaseStateSeeder.EndedAsync)
    [Given("^phase " + Q + " đã kết thúc ngày " + Q + "$")]
    public async Task PhaseEnded(string phase, string endedOn)
    {
        var phaseId = phases.IdOf(phase);
        DateOnly start;
        await using (var scope = ctx.Host.Services.CreateAsyncScope())
            start = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Phases.Where(p => p.Id == phaseId).Select(p => p.StartDate).SingleAsync();
        await seeder.EndedAsync(phaseId, start, Date(endedOn));
    }

    // @BR-f12-nhat-ky-checkin-007: bản mới (đã có hiệu lực theo ngày) đổi liều một bài — Phase.CreateVersion qua TrackingSeeder
    [Given("^coach (?:đã )?phát hành bản mới của phase " + Q + " hiệu lực từ " + Q + " đổi bài " + Q + @" thành (\d+) set (\d+) reps$")]
    public Task VersionChangesDose(string phase, string effective, string exercise, int sets, int reps) =>
        trackingSeeder.VersionAsync(phases.IdOf(phase), Date(effective), content => content with
        {
            Sessions = content.Sessions.Select(s => s with
            {
                Exercises = s.Exercises
                    .Select(e => e.Snapshot.Name == exercise ? e with { Dose = e.Dose with { Sets = sets, Reps = reps.ToString(CultureInfo.InvariantCulture) } } : e)
                    .ToList(),
            }).ToList(),
        });

    [Given("^coach (?:đã )?phát hành bản mới của phase " + Q + " hiệu lực từ " + Q + " bỏ bài " + Q + " khỏi buổi " + Q + "$")]
    public Task VersionDropsExercise(string phase, string effective, string exercise, string session) =>
        trackingSeeder.VersionAsync(phases.IdOf(phase), Date(effective), content => content with
        {
            Sessions = content.Sessions
                .Select(s => s.Name == session ? s with { Exercises = s.Exercises.Where(e => e.Snapshot.Name != exercise).ToList() } : s)
                .ToList(),
        });

    // ---------- Given: nhật ký (ghi qua API học viên) ----------

    // @BR-f12-nhat-ky-checkin-001 …: tiền đề "đã ghi set" — đi đúng đường API như học viên
    [Given("^học viên đã ghi set (\\d+) của bài " + Q + " ngày " + Q + " là (.+)$")]
    public Task AlreadySaved(int number, string exercise, string date, string set)
    {
        var (kg, reps) = ParseSet(set);
        return tracking.SaveSetOkAsync(Date(date), exercise, number, kg, reps);
    }

    // @BR-f12-nhat-ky-checkin-004 @BR-f12-nhat-ky-checkin-022: nhật ký Lưu dở / Hoàn thành có sẵn (ghi set rồi, nếu Hoàn thành thì PUT status)
    [Given("^nhật ký buổi " + Q + " ngày " + Q + " đang " + Q + " với set (\\d+) của bài " + Q + " là (.+)$")]
    public async Task LogInStatus(string session, string date, string status, int number, string exercise, string set)
    {
        var code = StatusCode(status);
        Assert.True(code is "Draft" or "Completed", $"Trạng thái \"{status}\" không dựng được kèm set.");
        var (kg, reps) = ParseSet(set);
        await tracking.SaveSetOkAsync(Date(date), exercise, number, kg, reps);
        if (code == "Completed")
            await tracking.SetStatusOkAsync(Date(date), code);
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, code), (log.SessionName, log.Status));
    }

    // @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-024: nhật ký Lưu dở chưa có set (PUT status Draft trên buổi Chưa ghi)
    [Given("^nhật ký buổi " + Q + " ngày " + Q + " đang " + Q + " chưa có set$")]
    public async Task LogWithoutSets(string session, string date, string status)
    {
        Assert.Equal("Draft", StatusCode(status));
        await tracking.SetStatusOkAsync(Date(date), "Draft");
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, 0), (log.SessionName, log.Exercises.Sum(e => e.Sets.Count)));
    }

    // @BR-f12-nhat-ky-checkin-021 @BR-f12-nhat-ky-checkin-024: buổi đã bỏ (PUT status Skipped trên buổi Chưa ghi tạo nhật ký Bỏ buổi)
    [Given("^nhật ký buổi " + Q + " ngày " + Q + " đang " + Q + "$")]
    // F12 T9 (BR-036): "Hoàn thành" / "Lưu dở" không nêu set → Hoàn thành cần ít nhất một set (BR-019) nên ghi 26 kg × 10 cho bài đầu; Lưu dở không set
    public async Task LogInStatusAlone(string session, string date, string status)
    {
        var code = StatusCode(status);
        Assert.Contains(code, new[] { "Skipped", "Draft", "Completed" });
        if (code == "Completed")
        {
            var first = (await tracking.SessionLogAsync(Date(date))).Exercises[0];
            await tracking.SaveSetOkAsync(Date(date), first.Name, 1, 26m, 10m);
        }
        await tracking.SetStatusOkAsync(Date(date), code);
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, code), (log.SessionName, log.Status));
    }

    // @BR-f12-nhat-ky-checkin-022: buổi Hoàn thành có tổng N set, trong đó bài nêu có M set (phần còn lại rải mỗi bài khác một set)
    [Given("^nhật ký buổi " + Q + " ngày " + Q + " đang " + Q + @" với (\d+) set, trong đó bài " + Q + @" có (\d+) set$")]
    public async Task CompletedLogWithSets(string session, string date, string status, int total, string exercise, int own)
    {
        Assert.Equal("Completed", StatusCode(status));
        for (var number = 1; number <= own; number++)
            await tracking.SaveSetOkAsync(Date(date), exercise, number, 20m, 10m);
        var others = (await tracking.SessionLogAsync(Date(date))).Exercises.Where(e => e.Name != exercise).Take(total - own).ToList();
        Assert.Equal(total - own, others.Count);
        foreach (var other in others)
            await tracking.SaveSetOkAsync(Date(date), other.Name, 1, 20m, 10m);
        await tracking.SetStatusOkAsync(Date(date), "Completed");
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, "Completed", total), (log.SessionName, log.Status, log.Exercises.Sum(e => e.Sets.Count)));
    }

    // @BR-f12-nhat-ky-checkin-020: bài có RIR thực tế và ghi chú sẵn (PUT exercises/{slot})
    [Given("^bài " + Q + " ngày " + Q + " có RIR thực tế " + Q + " và ghi chú " + Q + "$")]
    public Task ExerciseHasRirAndNote(string exercise, string date, string rir, string note) =>
        tracking.SaveExerciseOkAsync(Date(date), exercise, rir, note);

    [Given("^học viên đã ghi (\\d+) set của bài " + Q + " ngày " + Q + "$")]
    public async Task AlreadySavedCount(int count, string exercise, string date)
    {
        for (var number = 1; number <= count; number++)
            await tracking.SaveSetOkAsync(Date(date), exercise, number, 20m, 10m);
    }

    [Given("^học viên đã ghi bài " + Q + " ngày " + Q + " gồm (.+)$")]
    public async Task AlreadySavedList(string exercise, string date, string sets)
    {
        var number = 0;
        foreach (var (kg, reps) in ParseSets(sets))
            await tracking.SaveSetOkAsync(Date(date), exercise, ++number, kg, reps);
    }

    // @BR-f12-nhat-ky-checkin-025: nhật ký có mặt nhưng không có set của bài nêu — ghi một set ở bài khác để nhật ký tồn tại
    [Given("^học viên đã ghi buổi " + Q + " ngày " + Q + " không có set bài " + Q + "$")]
    public async Task LoggedWithoutExercise(string session, string date, string exercise)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
        await tracking.SaveSetOkAsync(Date(date), log.Exercises.First(e => e.Name != exercise).Name, 1, 20m, 10m);
    }

    // @BR-f12-nhat-ky-checkin-011 @BR-f12-nhat-ky-checkin-027: ghi set cho 3 trong 5 bài
    [Given("^học viên đã ghi set cho (\\d+) trong (\\d+) bài của buổi " + Q + " ngày " + Q + "$")]
    public async Task SavedForSomeExercises(int logged, int total, string session, string date)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, total), (log.SessionName, log.Exercises.Count));
        foreach (var exercise in log.Exercises.Take(logged))
            await tracking.SaveSetOkAsync(Date(date), exercise.Name, 1, 20m, 10m);
    }

    [Given("^học viên chưa ghi gì cho buổi " + Q + " ngày " + Q + "$")]
    public async Task NothingSaved(string session, string date)
    {
        Assert.Equal(0, await LogCountAsync(MeId, Date(date)));
        Assert.Equal(session, (await tracking.SessionLogAsync(Date(date))).SessionName); // buổi dự kiến của ngày, chưa ghi
    }

    // NFR-f12-nhat-ky-checkin-001: học viên khác có nhật ký (dựng thẳng DB — nhật ký F08 không có bản chụp)
    [Given("^học viên " + Q + " đã ghi nhật ký buổi " + Q + " ngày " + Q + "$")]
    public async Task OtherStudentLogged(string student, string session, string date)
    {
        Guid phaseId;
        await using (var scope = ctx.Host.Services.CreateAsyncScope())
        {
            var studentId = students.Ids[student];
            phaseId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Phases.Where(p => p.StudentId == studentId).Select(p => p.Id).FirstAsync();
        }
        await trackingSeeder.LogAsync(students.Ids[student], phaseId, Date(date), session, SessionLogStatus.Draft);
    }

    // ---------- When: ghi / xoá / xem ----------

    // @BR-f12-nhat-ky-checkin-001 …: PUT một set bằng token học viên (có thể nêu tên học viên khác — NFR-f12-nhat-ky-checkin-001)
    [When("^học viên ((?:\"[^\"]*\" )?)ghi set (\\d+) của bài " + Q + " ngày " + Q + " là (.+)$")]
    public async Task WriteSet(string studentQuoted, int number, string exercise, string date, string set)
    {
        var (kg, reps) = ParseSet(set);
        var student = studentQuoted.Trim().Trim('"');
        await tracking.PutSetAsync(Date(date), exercise, number, kg, reps, student.Length == 0 ? null : student);
    }

    // @BR-f12-nhat-ky-checkin-011 NFR-f12-nhat-ky-checkin-004: hai thiết bị — lần lưu sau thắng
    [Given("^điện thoại đã lưu set (\\d+) của bài " + Q + " ngày " + Q + " là (.+)$")]
    [When("^máy tính lưu set (\\d+) của bài " + Q + " ngày " + Q + " là (.+)$")]
    public async Task DeviceSaves(int number, string exercise, string date, string set)
    {
        var (kg, reps) = ParseSet(set);
        await tracking.SaveSetOkAsync(Date(date), exercise, number, kg, reps);
    }

    // @BR-f12-nhat-ky-checkin-013
    [When("^học viên xoá set (\\d+) của bài " + Q + " ngày " + Q + "$")]
    public async Task DeleteSet(int number, string exercise, string date)
    {
        var response = await tracking.DeleteSetAsync(Date(date), exercise, number);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024: PUT status — mã trạng thái theo động từ của câu
    [When("^học viên (hoàn thành|bỏ|lưu dở) buổi " + Q + " ngày " + Q + "$")]
    public async Task ChangeStatus(string verb, string session, string date)
    {
        _ = session; // buổi của ngày; lệnh chỉ cần ngày
        _uncheckedStatus = await tracking.SetStatusAsync(Date(date), verb switch { "hoàn thành" => "Completed", "bỏ" => "Skipped", _ => "Draft" });
        _statusJustSent = true;
    }

    /// <summary>
    /// Lệnh đổi trạng thái phải thành công trừ khi bước ngay sau là "học viên bị từ chối vì …" (bước đó kiểm mã lỗi và xoá <see cref="_uncheckedStatus"/>).
    /// </summary>
    [AfterStep]
    [Scope(Feature = Feature)]
    public async Task StatusChangeMustSucceed()
    {
        if (_statusJustSent)
        {
            _statusJustSent = false;
            return;
        }
        await AssertStatusSucceededAsync();
    }

    [AfterScenario]
    [Scope(Feature = Feature)]
    public Task StatusChangeMustSucceedAtEnd() => AssertStatusSucceededAsync();

    private async Task AssertStatusSucceededAsync()
    {
        if (_uncheckedStatus is not { } response)
            return;
        _uncheckedStatus = null;
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Đổi trạng thái buổi: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    // @BR-f12-nhat-ky-checkin-015: PUT RIR thực tế, giữ ghi chú hiện có của bài (như màn hình gửi cả hai)
    [When("^học viên ghi RIR thực tế " + Q + " cho bài " + Q + " ngày " + Q + "$")]
    public async Task WriteRir(string rir, string exercise, string date) =>
        await tracking.SaveExerciseAsync(Date(date), exercise, rir, (await ExerciseOnAsync(exercise, date)).Note);

    // @BR-f12-nhat-ky-checkin-016: PUT ghi chú, giữ RIR thực tế hiện có của bài
    [When("^học viên ghi chú " + Q + " cho bài " + Q + " ngày " + Q + "$")]
    public async Task WriteNote(string note, string exercise, string date) =>
        await tracking.SaveExerciseAsync(Date(date), exercise, (await ExerciseOnAsync(exercise, date)).ActualRir, note);

    // @BR-f12-nhat-ky-checkin-011: mỗi lần đọc là một phiên đăng nhập mới (thiết bị khác), luôn đọc từ máy chủ
    [When("^học viên xem nhật ký buổi " + Q + " ngày " + Q + " trên một thiết bị khác$")]
    public Task ViewLogOtherDevice(string session, string date) => ViewLog(session, date);

    // NFR-f12-nhat-ky-checkin-001: học viên xem nhật ký của ngày bằng token của chính mình
    [When("^học viên " + Q + " xem nhật ký ngày " + Q + "$")]
    public async Task OtherViewsLog(string student, string date) => await tracking.TrySessionLogAsync(Date(date), student);

    // NFR-f12-nhat-ky-checkin-004: hai thiết bị cùng ghi set đầu tiên của buổi chưa có nhật ký
    [When("^học viên cùng lúc ghi set (\\d+) của bài " + Q + " từ điện thoại và set (\\d+) từ máy tính cho buổi " + Q + " ngày " + Q + "$")]
    public async Task WriteConcurrently(int first, string exercise, int second, string session, string date)
    {
        var day = Date(date);
        Assert.Equal(session, (await tracking.SessionLogAsync(day)).SessionName);
        var slot = await tracking.SlotOfAsync(day, exercise);
        var token = await myPlan.TokenAsync(); // một token cho cả hai request song song
        var responses = await Task.WhenAll(
            myPlan.SendWithTokenAsync(HttpMethod.Put, MyTrackingApi.SetUrl(day, slot, first), new { kg = 26m, reps = 10m }, token),
            myPlan.SendWithTokenAsync(HttpMethod.Put, MyTrackingApi.SetUrl(day, slot, second), new { kg = 26m, reps = 9m }, token));
        foreach (var response in responses)
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- Then ----------

    // @BR-f12-nhat-ky-checkin-001 …: lý do từ chối ↔ HTTP + mã (tech-design §3). Chỉ lý do của nhật ký (Task 7); check-in thêm ở Task 9.
    // F09 Task 10: lý do của review (tuần chưa tới ngày cuối, stress, link, kết thúc coaching, đã phản hồi) — scenario đã gửi lệnh ghi review thì kiểm
    // phản hồi của lệnh đó (MyReviewApi.LastWrite, khi nó là phản hồi cuối cùng của scenario) theo ReviewReason.
    [Then("^học viên bị từ chối vì (ngày \"[^\"]*\" không có buổi tập|ngày \"[^\"]*\" chưa tới|phase không đang chạy|đã kết thúc coaching|kg không hợp lệ|reps không hợp lệ|set phải có reps|mỗi bài tối đa 10 set|bài không có trong buổi|buổi chưa có set nào|tuần \\d+ chưa tới ngày cuối|chưa chọn mức stress|link không phải Google Drive|review tuần \\d+ đã được phản hồi)$")]
    public async Task Rejected(string reason)
    {
        _uncheckedStatus = null; // bước này kiểm chính phản hồi bị từ chối
        if (reviews.IsLastResponse(ctx.LastResponse) && reviews.LastWrite is { } written)
        {
            var (reviewStatus, reviewCode) = ReviewReason(reason);
            Assert.True(written.Status == reviewStatus, $"{(int)written.Status}: {written.Body}");
            Assert.Equal(reviewCode, reviews.LastWriteCode());
            return;
        }
        var (status, code) = Regex.IsMatch(reason, "^ngày .* không có buổi tập$") ? (HttpStatusCode.NotFound, "training_log.no_session")
            : Regex.IsMatch(reason, "^ngày .* chưa tới$") ? (HttpStatusCode.BadRequest, "training_log.future_day")
            : Reasons[reason];
        var response = tracking.LastResponse ?? throw new InvalidOperationException("Scenario chưa gửi lệnh ghi nhật ký.");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode}: {body}");
        // reps "8,5" không bind được vào số nguyên: model binding trả 400 "request.invalid" — chỉ chấp nhận khi reps vừa gửi là số thập phân;
        // reps nguyên ngoài khoảng (-1, 101) phải trả đúng mã nghiệp vụ. 400 không mã không bao giờ pass.
        var actual = await tracking.LastErrorAsync();
        var nonInteger = tracking.LastReps is { } r && r != decimal.Truncate(r);
        if (code == "set_log.reps_invalid" && nonInteger)
            Assert.Equal("request.invalid", actual);
        else
            Assert.Equal(code, actual);
    }

    [Then("^ngày " + Q + " không có nhật ký$")]
    public async Task NoLog(string date) => Assert.Equal(0, await LogCountAsync(MeId, Date(date)));

    [Then("^học viên " + Q + " không có nhật ký ngày " + Q + "$")]
    public async Task OtherHasNoLog(string student, string date) => Assert.Equal(0, await LogCountAsync(students.Ids[student], Date(date)));

    // @BR-f12-nhat-ky-checkin-003
    [Then("^buổi " + Q + " ngày " + Q + " có nhật ký$")]
    public async Task HasLog(string session, string date)
    {
        Assert.Equal(session, (await tracking.SessionLogAsync(Date(date))).SessionName);
        Assert.Equal(1, await LogCountAsync(MeId, Date(date)));
    }

    // NFR-f12-nhat-ky-checkin-001: nhật ký / ngày của học viên khác coi như không tồn tại (404, không có nội dung)
    [Then("^học viên " + Q + " không thấy nhật ký nào ngày " + Q + "$")]
    public void OtherSeesNoLog(string student, string date)
    {
        _ = (student, date); // phản hồi đã gửi bằng token của học viên đó ở bước When
        Assert.Equal(HttpStatusCode.NotFound, tracking.LastResponse!.StatusCode);
        Assert.Null(tracking.LastLog);
    }

    // @BR-f12-nhat-ky-checkin-011 …: set của bài trong nhật ký đọc từ máy chủ
    [Then("^nhật ký buổi " + Q + " ngày " + Q + " có set (\\d+) của bài " + Q + " là (.+)$")]
    public async Task LogHasSet(string session, string date, int number, string exercise, string set)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
        var (kg, reps) = ParseSet(set);
        var saved = Assert.Single(log.Exercises.Single(e => e.Name == exercise).Sets, s => s.Number == number);
        Assert.Equal((kg, (int?)reps), (saved.Kg, (int?)saved.Reps));
    }

    [Then("^nhật ký buổi " + Q + " ngày " + Q + @" có (\d+) set$")]
    public async Task LogHasSets(string session, string date, int count)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
        Assert.Equal(count, log.Exercises.Sum(e => e.Sets.Count));
    }

    [Then("^nhật ký buổi " + Q + " ngày " + Q + @" có (\d+) set của bài " + Q + "$")]
    public async Task LogHasSetsOfExercise(string session, string date, int count, string exercise)
    {
        Assert.Equal(session, (await tracking.SessionLogAsync(Date(date))).SessionName);
        Assert.Equal(count, (await ExerciseOnAsync(exercise, date)).Sets.Count);
    }

    // @BR-f12-nhat-ky-checkin-018 @BR-f12-nhat-ky-checkin-011
    [Then("^nhật ký buổi " + Q + " ngày " + Q + " ở trạng thái " + Q + @"((?: với tiến độ ""\d+/\d+ bài"")?)$")]
    public async Task LogStatus(string session, string date, string status, string progress)
    {
        var m = Regex.Match(progress, @"(\d+)/(\d+)");
        string? logged = m.Success ? m.Groups[1].Value : null, total = m.Success ? m.Groups[2].Value : null;
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, StatusCode(status)), (log.SessionName, log.Status));
        if (logged is not null)
            Assert.Equal(new MyLogProgressDto(int.Parse(logged, CultureInfo.InvariantCulture), int.Parse(total!, CultureInfo.InvariantCulture)), log.Progress);
    }

    // @BR-f12-nhat-ky-checkin-017: đúng một nhật ký, một trạng thái (đọc lại từ máy chủ)
    [Then("^buổi " + Q + " ngày " + Q + " chỉ ở trạng thái " + Q + "$")]
    public async Task OnlyInStatus(string session, string date, string status)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, StatusCode(status)), (log.SessionName, log.Status));
        Assert.Equal(1, await LogCountAsync(MeId, Date(date)));
    }

    // @BR-f12-nhat-ky-checkin-022 @BR-f12-nhat-ky-checkin-024: trạng thái + set còn nguyên
    [Then("^nhật ký buổi " + Q + " ngày " + Q + " ở trạng thái " + Q + @" với set (\d+) của bài " + Q + " là (.+)$")]
    public async Task LogStatusWithSet(string session, string date, string status, int number, string exercise, string set)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, StatusCode(status)), (log.SessionName, log.Status));
        var (kg, reps) = ParseSet(set);
        var saved = Assert.Single(log.Exercises.Single(e => e.Name == exercise).Sets, s => s.Number == number);
        Assert.Equal((kg, (int?)reps), (saved.Kg, (int?)saved.Reps));
    }

    // @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024: trạng thái, không còn set nào
    [Then("^nhật ký buổi " + Q + " ngày " + Q + " ở trạng thái " + Q + " và (?:không còn set nào|chưa có set)$")]
    public async Task LogStatusWithoutSets(string session, string date, string status)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal((session, StatusCode(status), 0), (log.SessionName, log.Status, log.Exercises.Sum(e => e.Sets.Count)));
    }

    // @BR-f12-nhat-ky-checkin-015
    [Then("^bài " + Q + " trong nhật ký ngày " + Q + " có RIR thực tế " + Q + "$")]
    public async Task HasActualRir(string exercise, string date, string rir) =>
        Assert.Equal(rir, (await ExerciseOnAsync(exercise, date)).ActualRir);

    [Then("^bài " + Q + " trong nhật ký ngày " + Q + " chưa có RIR thực tế$")]
    public async Task NoActualRir(string exercise, string date) => Assert.Null((await ExerciseOnAsync(exercise, date)).ActualRir);

    // @BR-f12-nhat-ky-checkin-016: ghi chú theo bài, không có ghi chú chung của buổi
    [Then("^bài " + Q + " trong nhật ký ngày " + Q + " không có ghi chú$")]
    public async Task NoNote(string exercise, string date) => Assert.Null((await ExerciseOnAsync(exercise, date)).Note);

    [Then("^ghi chú " + Q + " gắn với bài " + Q + " và các bài khác của buổi không có ghi chú$")]
    public async Task NoteOnlyOnExercise(string note, string exercise)
    {
        var log = await tracking.SessionLogAsync(tracking.LastDate ?? throw new InvalidOperationException("Scenario chưa ghi ghi chú."));
        Assert.Equal(note, log.Exercises.Single(e => e.Name == exercise).Note);
        Assert.All(log.Exercises.Where(e => e.Name != exercise), e => Assert.Null(e.Note));
    }

    // @BR-f12-nhat-ky-checkin-020: bỏ buổi xoá RIR thực tế nhưng giữ ghi chú
    [Then("^bài " + Q + " ngày " + Q + " chưa có RIR thực tế nhưng vẫn có ghi chú " + Q + "$")]
    public async Task NoRirButNote(string exercise, string date, string note)
    {
        var planned = await ExerciseOnAsync(exercise, date);
        Assert.Null(planned.ActualRir);
        Assert.Equal(note, planned.Note);
    }

    // @BR-f12-nhat-ky-checkin-005: học viên đã kết thúc coaching vẫn xem lại được set đã ghi (sau bước xem nhật ký)
    [Then(@"^học viên thấy set (\d+) của bài " + Q + " là (.+)$")]
    public void SeesSet(int number, string exercise, string set)
    {
        var (kg, reps) = ParseSet(set);
        var saved = Assert.Single(ViewedLog.Exercises.Single(e => e.Name == exercise).Sets, s => s.Number == number);
        Assert.Equal((kg, (int?)reps), (saved.Kg, (int?)saved.Reps));
    }

    // @BR-f12-nhat-ky-checkin-027
    [Then("^tiến độ ghi của buổi " + Q + " ngày " + Q + " là " + Q + "$")]
    public async Task Progress(string session, string date, string text)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
        Assert.Equal($"{log.Progress.Logged}/{log.Progress.Total} bài", text);
    }

    // @BR-f12-nhat-ky-checkin-011: máy chủ trả đủ set của các bài đã ghi
    [Then("^học viên thấy đủ các set của (\\d+) bài đã ghi$")]
    public void SeesSavedExercises(int count) => Assert.Equal(count, ViewedLog.Exercises.Count(e => e.Sets.Count > 0));

    // @BR-f12-nhat-ky-checkin-013
    [Then("^bài " + Q + " trong nhật ký ngày " + Q + " còn set 1 và set 3$")]
    public async Task OnlySetsOneAndThree(string exercise, string date) =>
        Assert.Equal(new[] { 1, 3 }, (await ExerciseOnAsync(exercise, date)).Sets.Select(s => s.Number).ToArray());

    // @BR-f12-nhat-ky-checkin-026: "468 kg"
    [Then("^volume bài " + Q + " trong nhật ký ngày " + Q + " là " + Q + "$")]
    public async Task VolumeOn(string exercise, string date, string text) =>
        Assert.Equal(text, VolumeText((await ExerciseOnAsync(exercise, date)).Volume));

    [Then("^volume bài " + Q + " là " + Q + "$")]
    public void Volume(string exercise, string text) =>
        Assert.Equal(text, VolumeText(ViewedLog.Exercises.Single(e => e.Name == exercise).Volume));

    // @BR-f12-nhat-ky-checkin-007: chỉ tiêu theo bản chụp của nhật ký ("8–10" ↔ mã "8-10")
    [Then("^chỉ tiêu bài " + Q + @" trong nhật ký((?: ngày ""[^""]*"")?) là (\d+) set (\S+) reps$")]
    public async Task PlannedTarget(string exercise, string dateQuoted, int sets, string reps)
    {
        var dateText = dateQuoted.Replace("ngày", "").Trim().Trim('"');
        string? date = dateText.Length == 0 ? null : dateText;
        var log = date is null ? ViewedLog : await tracking.SessionLogAsync(Date(date));
        var planned = log.Exercises.Single(e => e.Name == exercise);
        Assert.Equal((sets, reps), (planned.PlannedSets, PlanExerciseApi.Display(planned.PlannedReps)));
    }

    [Then("^chỉ tiêu trong nhật ký vẫn có bài " + Q + "$")]
    public void PlannedStillHas(string exercise) => Assert.Contains(exercise, ViewedLog.Exercises.Select(e => e.Name));

    // @BR-f12-nhat-ky-checkin-025: lần trước của bài
    [Then("^lần trước của bài " + Q + " là ngày " + Q + ": (.+)$")]
    public void PreviousIs(string exercise, string date, string sets)
    {
        var previous = ViewedLog.Exercises.Single(e => e.Name == exercise).Previous;
        Assert.NotNull(previous);
        Assert.Equal(Date(date), previous!.Date);
        Assert.Equal(ParseSets(sets).Select(s => (s.Kg, (int?)s.Reps)).ToList(), previous.Sets.Select(s => (s.Kg, (int?)s.Reps)).ToList());
    }

    [Then("^bài " + Q + " không có lần trước$")]
    public void NoPrevious(string exercise) => Assert.Null(ViewedLog.Exercises.Single(e => e.Name == exercise).Previous);

    // @BR-f12-nhat-ky-checkin-038: coach thấy volume tính lại theo số mới (tiến độ phase F08)
    [Then("^volume bài " + Q + @" tuần (\d+) trong tiến độ phase của coach là " + Q + "$")]
    public async Task CoachSeesVolume(string exercise, int week, string text)
    {
        var response = await ctx.GetAsync($"/api/admin/students/{MeId}/phases/{phases.IdOf(phases.Phase)}/progress", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var progress = (await response.Content.ReadFromJsonAsync<PhaseProgressDto>())!;
        var kg = progress.Weeks.Single(w => w.Number == week).Volume.Where(v => v.Name == exercise).Sum(v => v.Kg);
        Assert.Equal(text, VolumeText(kg));
    }

    // NFR-f12-nhat-ky-checkin-004: một nhật ký, đủ hai set (set khác nhau từ hai thiết bị đều được giữ)
    [Then("^buổi " + Q + " ngày " + Q + " có đúng một nhật ký với cả set 1 và set 2$")]
    public async Task OneLogBothSets(string session, string date)
    {
        Assert.Equal(1, await LogCountAsync(MeId, Date(date)));
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
        Assert.Equal([1, 2], log.Exercises.SelectMany(e => e.Sets).Select(s => s.Number).Order().ToArray());
    }
}
