using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 4 — học viên đăng nhập web học viên, dựng phase / phiên bản / dời buổi / nhật ký cho "học viên đó" (dùng chung Task 5–8), trang Hôm nay,
/// cô lập dữ liệu (NFR-f11-hom-nay-lich-dinh-duong-001, NFR-f11-hom-nay-lich-dinh-duong-002). @ADR-f11-hom-nay-lich-dinh-duong-007.
/// </summary>
[Binding]
public sealed class StudentPlanSteps(AcceptanceContext ctx, MyPlanApi myPlan, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PhaseStateSeeder seeder, TrackingSeeder tracking, PlanExerciseApi planExercises)
{
    private const string Q = @"""([^""]*)""";
    private const string W = PhaseSessionApi.WeekdayPattern;
    private const string Day = "(?:thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    /// <summary>Lịch tuần: một hoặc nhiều `thứ X tập "Buổi"` cách nhau ", " (bắt buộc bắt đầu bằng thứ).</summary>
    private const string S = "(" + Day + @" tập ""[^""]*""(?:, " + Day + @" tập ""[^""]*"")*)";

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, Vi);

    private Guid ThatPhase => phases.IdOf(phases.Phase);

    private Guid MeId => students.Ids[myPlan.Me];

    private static IReadOnlyList<(string Session, int Weekday, string Exercise)> Schedule(string text) =>
        Regex.Matches(text, "(" + Day + @") tập ""([^""]*)""")
            .Select(m => (m.Groups[2].Value, PhaseSessionApi.Weekday(m.Groups[1].Value), MyPlanApi.DefaultExercise))
            .ToList();

    private static void AssertWeekday(string weekday, DateOnly date) =>
        Assert.Equal(PhaseSessionApi.Weekday(weekday), PhaseSession.WeekdayOf(date));

    private static PhaseContent Rename(PhaseContent content, string weekday, string name)
    {
        var day = PhaseSessionApi.Weekday(weekday);
        Assert.Contains(content.Sessions, s => s.Weekday == day);
        return content with { Sessions = content.Sessions.Select(s => s.Weekday == day ? s with { Name = name } : s).ToList() };
    }

    private static string TargetText(MyTargetDto target) => target.Kind switch
    {
        "Range" => $"{target.From.ToString("#,0.##", Vi)}–{target.To!.Value.ToString("#,0.##", Vi)}",
        "AtLeast" => $"từ {target.From.ToString("#,0.##", Vi)}",
        _ => target.From.ToString("#,0.##", Vi),
    };

    private MyTodayDto LastToday => myPlan.LastToday ?? throw new InvalidOperationException("Scenario chưa xem trang hôm nay.");

    // ---------- Background / thời điểm ----------

    // @BR-f11-hom-nay-lich-dinh-duong-005: "23/11/2026 23:59" giờ Việt Nam (vẫn là ngày 23/11 theo giờ VN, 16:59 UTC); F09 thêm giây ("23/11/2026 23:59:59")
    [Given("^bây giờ là " + Q + " theo giờ Việt Nam$")]
    public Task NowIs(string text)
    {
        var parts = text.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture);
        return students.MoveClockToAsync(StepText.VietnamTime(parts[0], time.Hour, time.Minute, time.Second));
    }

    // ---------- Given: phase của "học viên đó" ----------

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, " + S + "$")]
    public Task ThatRunningWith(string phase, string start, int weeks, string schedule) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Running);

    // @BR-f11-hom-nay-lich-dinh-duong-017: "N buổi mỗi tuần" — buổi nêu tên + buổi lấp từ lịch đủ buổi F06a (T3 Pull, T5 Upper, T6 Legs…) tới đủ N buổi
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, (\d+) buổi mỗi tuần, " + S + "$")]
    public Task ThatRunningPerWeek(string phase, string start, int weeks, int perWeek, string schedule)
    {
        var sessions = Schedule(schedule).ToList();
        foreach (var full in PhaseLifecycleApi.FullSessions)
        {
            if (sessions.Count >= perWeek)
                break;
            if (sessions.All(s => s.Weekday != full.Weekday && s.Session != full.Session))
                sessions.Add(full);
        }
        Assert.Equal(perWeek, sessions.Count);
        return myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, sessions, PhaseStatus.Running, perWeek);
    }

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, buổi " + Q + " " + W + " có bài " + Q + "$")]
    public Task ThatRunningSessionExercise(string phase, string start, int weeks, string session, string weekday, string exercise) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, [(session, PhaseSessionApi.Weekday(weekday), exercise)], PhaseStatus.Running);

    // @BR-f11-hom-nay-lich-dinh-duong-005: chỉ tiêu bước của nội dung phase (lịch đủ buổi F06a)
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu bước " + Q + " đến " + Q + "$")]
    public Task ThatRunningStepsTarget(string phase, string start, int weeks, string from, string to) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running,
            targets: new TargetsCommand(new TargetCommand("Range", Number(from), Number(to)), null, null, null, null));

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, " + S + ", đã kết thúc ngày " + Q + "$")]
    public Task ThatEndedWith(string phase, string start, int weeks, string schedule, string endedOn) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Ended, endedOn: Date(endedOn));

    // @BR-f14-chinh-hanh-vi-nho-010
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu bước " + Q + " và nước " + Q + "$")]
    public Task ThatRunningStepsAndWater(string phase, string start, int weeks, string steps, string water) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running,
            targets: new TargetsCommand(Coaching.Acceptance.Support.TargetText.Parse("bước", steps), null,
                Coaching.Acceptance.Support.TargetText.Parse("nước", water), null, null));

    // @BR-f14-chinh-hanh-vi-nho-010
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu bước " + Q + ", không có chỉ tiêu nước$")]
    public Task ThatRunningStepsNoWater(string phase, string start, int weeks, string steps) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running,
            targets: new TargetsCommand(Coaching.Acceptance.Support.TargetText.Parse("bước", steps), null, null, null, null));

    // @BR-f14-chinh-hanh-vi-nho-010: bản 2 tạo ngay ngày hiệu lực (createdOn) — tạo "hôm nay" 16/12 với hiệu lực 14/12 bị Phase.CheckEffectiveDate từ chối
    [Given("^phase đó có bản 2 hiệu lực từ " + Q + " với chỉ tiêu bước " + Q + "$")]
    public Task Version2Steps(string effective, string steps) =>
        myPlan.CreateVersionAsync(ThatPhase, Date(effective),
            c => c with { Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.AtLeast, Number(steps.Replace("từ ", "")), null) } },
            createdOn: Date(effective));

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, đã kết thúc ngày " + Q + "$")]
    public Task ThatEnded(string phase, string start, int weeks, string endedOn) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Ended, endedOn: Date(endedOn));

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, " + S + ", đang tạm dừng từ " + Q + "$")]
    public Task ThatPausedWith(string phase, string start, int weeks, string schedule, string pausedOn) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Paused, pausedOn: Date(pausedOn));

    // @BR-f11-hom-nay-lich-dinh-duong-001: buổi xếp đúng thứ của ngày bắt đầu (tuần 1 có buổi); tạm dừng: bắt đầu trước ngày dừng 7 ngày; đã kết thúc:
    // 4 tuần kết thúc đúng ngày nêu
    [Given("^học viên đó có phase " + Q + " (đang chạy từ|đang tạm dừng từ|đã kết thúc ngày) " + Q + " với buổi " + Q + " có bài " + Q + "$")]
    public Task ThatWithSession(string phase, string state, string date, string session, string exercise)
    {
        var day = Date(date);
        var (status, start) = state switch
        {
            "đang chạy từ" => (PhaseStatus.Running, day),
            "đang tạm dừng từ" => (PhaseStatus.Paused, day.AddDays(-7)),
            _ => (PhaseStatus.Ended, day.AddDays(-(7 * 4 - 1))),
        };
        return myPlan.SeedAsync(myPlan.Me, phase, start, 4, [(session, PhaseSession.WeekdayOf(start), exercise)], status,
            endedOn: status == PhaseStatus.Ended ? day : null, pausedOn: status == PhaseStatus.Paused ? day : null);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002
    [Given("^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + " với buổi " + Q + " có bài " + Q + "$")]
    public Task ThatScheduledWithSession(string phase, string start, string session, string exercise) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), 4, [(session, PhaseSession.WeekdayOf(Date(start)), exercise)], PhaseStatus.Scheduled);

    // @BR-f11-hom-nay-lich-dinh-duong-003
    [Given("^học viên đó có phase nháp " + Q + " bắt đầu " + Q + "$")]
    public Task ThatDraft(string phase, string start) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), 4, PhaseLifecycleApi.FullSessions, PhaseStatus.Draft);

    // @BR-f11-hom-nay-lich-dinh-duong-004
    [Given("^học viên đó chỉ có phase nháp " + Q + "$")]
    public Task ThatOnlyDraft(string phase) =>
        myPlan.SeedAsync(myPlan.Me, phase, PhaseLifecycleApi.DraftStart, 4, PhaseLifecycleApi.FullSessions, PhaseStatus.Draft);

    // @BR-f11-hom-nay-lich-dinh-duong-004 (dòng Examples 1): kết thúc hôm qua, chạy từ hôm nay, lên lịch ngày nêu
    [Given("^học viên đó có phase " + Q + " đã kết thúc, phase " + Q + " đang chạy và phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    public async Task ThatEndedRunningScheduled(string ended, string running, string scheduled, string start)
    {
        await lifecycle.SeedEndedAsync(myPlan.Me, ended, myPlan.Today.AddDays(-1));
        await lifecycle.SeedRunningAsync(myPlan.Me, running, myPlan.Today);
        await lifecycle.SeedScheduledAsync(myPlan.Me, scheduled, Date(start));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004 (dòng Examples 2)
    [Given("^học viên đó có phase " + Q + " đã kết thúc, phase " + Q + " đã lên lịch bắt đầu " + Q + " và " + Q + " bắt đầu " + Q + "$")]
    public async Task ThatEndedAndTwoScheduled(string ended, string first, string firstStart, string second, string secondStart)
    {
        await lifecycle.SeedEndedAsync(myPlan.Me, ended, myPlan.Today.AddDays(-1));
        await lifecycle.SeedScheduledAsync(myPlan.Me, first, Date(firstStart));
        await lifecycle.SeedScheduledAsync(myPlan.Me, second, Date(secondStart));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004 (dòng Examples 3)
    [Given("^học viên đó có chỉ phase " + Q + " đã kết thúc ngày " + Q + "$")]
    public Task ThatOnlyEnded(string phase, string endedOn) => lifecycle.SeedEndedAsync(myPlan.Me, phase, Date(endedOn));

    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, " + S + "$")]
    public Task NamedRunningWith(string student, string phase, string start, int weeks, string schedule) =>
        myPlan.SeedAsync(student, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Running);

    // @BR-f11-hom-nay-lich-dinh-duong-007: khoảng dừng đã đóng [từ, tiếp tục); F13: bản chờ lùi như Phase.Resume (BR-f10-chuyen-phase-022)
    [Given("^phase " + Q + " đã tạm dừng từ " + Q + " và tiếp tục ngày " + Q + "$")]
    public async Task PausedAndResumed(string phase, string from, string resumedOn)
    {
        var days = Date(resumedOn).DayNumber - Date(from).DayNumber;
        await seeder.PastPauseAsync(phases.IdOf(phase), Date(from), days);
        await myPlan.ShiftPendingAsync(phases.IdOf(phase), Date(from), days);
    }

    [Given("^học viên đó có trạng thái coaching (Tạm dừng|Đã kết thúc)$")]
    public Task ThatCoaching(string status) =>
        myPlan.SetCoachingAsync(myPlan.HasMe ? MeId : students.Ids[phases.Student], // F09 file coach: "học viên đó" = học viên của Background
            status == "Tạm dừng" ? CoachingStatus.Paused : CoachingStatus.Ended);

    // ---------- Given: phiên bản giáo án (@BR-f11-hom-nay-lich-dinh-duong-005, @BR-f11-hom-nay-lich-dinh-duong-006) ----------

    [Given("^Bản 2 của phase đó hiệu lực từ " + Q + " đặt chỉ tiêu bước " + Q + " đến " + Q + "$")]
    public Task VersionStepsTarget(string effective, string from, string to) =>
        myPlan.CreateVersionAsync(ThatPhase, Date(effective),
            c => c with { Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.Range, Number(from), Number(to)) } });

    [Given("^Bản 2 của phase đó chờ hiệu lực từ " + Q + " đổi buổi " + W + " thành " + Q + " và buổi " + W + " thành " + Q + "$")]
    public Task PendingVersionRename(string effective, string firstDay, string firstName, string secondDay, string secondName)
    {
        Assert.True(Date(effective) > myPlan.Today, "Bản chờ phải hiệu lực sau hôm nay.");
        return myPlan.CreateVersionAsync(ThatPhase, Date(effective), c => Rename(Rename(c, firstDay, firstName), secondDay, secondName));
    }

    [Given("^Bản 2 của phase đó hiệu lực từ " + Q + " đổi buổi " + W + " thành " + Q + " đã bị huỷ$")]
    public async Task CancelledVersion(string effective, string weekday, string name)
    {
        var versionId = await myPlan.CreateVersionAsync(ThatPhase, Date(effective), c => Rename(c, weekday, name));
        await myPlan.CancelVersionAsync(ThatPhase, versionId);
    }

    [Given("^Bản 2 của phase đó hiệu lực từ " + Q + " đổi bài của buổi " + Q + " thành " + Q + "$")]
    public async Task VersionExercise(string effective, string session, string exercise)
    {
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        await myPlan.CreateVersionAsync(ThatPhase, Date(effective), c =>
        {
            Assert.Contains(c.Sessions, s => s.Name == session);
            return c with
            {
                Sessions = c.Sessions.Select(s => s.Name != session ? s : s with
                {
                    Exercises = [new SessionExerciseContent(Guid.CreateVersion7(), exerciseId,
                        new ExerciseSnapshot(exercise, "Ngực", "Machine", null), PlanDose.Default, null)],
                }).ToList(),
            };
        });
    }

    // ---------- Given: ghi chú nội bộ (NFR-f11-hom-nay-lich-dinh-duong-002) ----------

    [Given("^học viên đó có ghi chú hồ sơ nội bộ " + Q + "$")]
    public Task ThatInternalNote(string note) => students.UpdateNoteOkAsync(myPlan.Me, note);

    [Given("^học viên đó có phase " + Q + " đã kết thúc với lý do và mục tiêu phase tiếp theo " + Q + "$")]
    public async Task ThatEndedWithNextNote(string phase, string note)
    {
        var phaseId = await lifecycle.SeedEndedAsync(myPlan.Me, phase, myPlan.Today.AddDays(-1));
        await seeder.ConclusionAsync(phaseId, PhaseLifecycleApi.DefaultConclusion, note);
    }

    // F09 NFR-f09-review-tuan-002: như câu trên nhưng giữ phase đang nói tới của scenario (review tuần N vẫn của phase Background)
    [Given("^học viên đó có phase " + Q + " đã kết thúc với mục tiêu phase tiếp theo " + Q + "$")]
    public async Task ThatEndedWithNextGoal(string phase, string note)
    {
        var current = phases.CurrentPhase;
        await ThatEndedWithNextNote(phase, note);
        phases.CurrentPhase = current;
    }

    [Given("^phase " + Q + " có thực đơn gốc và Bản 2 với lý do sửa " + Q + "$")]
    public Task OriginalMenuAndRevision(string phase, string reason) => myPlan.OriginalMenuAndRevisionAsync(phases.IdOf(phase), reason);

    // ---------- Given: dời buổi, nhật ký (ghi thẳng DB — không phụ thuộc API dời của Task 6) ----------

    [Given("^buổi " + Q + " " + W + " " + Q + " đã được dời sang " + W + " " + Q + "$")]
    public async Task Moved(string session, string fromDay, string from, string toDay, string to)
    {
        AssertWeekday(fromDay, Date(from));
        AssertWeekday(toDay, Date(to));
        Assert.False(string.IsNullOrWhiteSpace(session));
        await tracking.MoveAsync(ThatPhase, Date(from), Date(to));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-012: nhật ký mọi trạng thái
    [Given("^buổi " + Q + " ngày " + Q + " đã có nhật ký (Hoàn thành|Lưu dở|Bỏ buổi)$")]
    public Task SessionLogged(string session, string date, string status) =>
        tracking.LogAsync(MeId, ThatPhase, Date(date), session, status switch
        {
            "Hoàn thành" => SessionLogStatus.Completed,
            "Lưu dở" => SessionLogStatus.Draft,
            _ => SessionLogStatus.Skipped,
        });

    [Given("^buổi " + Q + " ngày " + Q + " chưa có nhật ký$")]
    public async Task SessionNotLogged(string session, string date)
    {
        Assert.False(string.IsNullOrWhiteSpace(session));
        Assert.Equal(0, await myPlan.LogCountAsync(ThatPhase, Date(date)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016
    [Given("^ngày nghỉ " + W + " " + Q + " đã có nhật ký$")]
    public Task RestDayLogged(string weekday, string date)
    {
        AssertWeekday(weekday, Date(date));
        return tracking.LogAsync(MeId, ThatPhase, Date(date), "Buổi tự do", SessionLogStatus.Completed);
    }

    // ---------- When ----------

    [When("^học viên xem trang hôm nay$")]
    public Task ViewToday() => myPlan.TodayAsync();

    // NFR-f11-hom-nay-lich-dinh-duong-001
    [When("^coach xem trang hôm nay dành cho học viên$")]
    public Task CoachViewsToday() => ctx.GetAsync(MyPlanApi.TodayUrl, students.AdminToken);

    // ---------- Then: trang hôm nay ----------

    // @BR-f11-hom-nay-lich-dinh-duong-005
    [Then("^chỉ tiêu bước hôm nay là " + Q + "$")]
    public void StepsTargetIs(string expected) =>
        Assert.Equal(expected, TargetText(LastToday.Targets?.Steps ?? throw new InvalidOperationException("Hôm nay không có chỉ tiêu bước.")));

    [Then("^hôm nay học viên không có buổi tập$")]
    public void NoSessionToday() => Assert.Null(LastToday.Session);

    // @BR-f11-hom-nay-lich-dinh-duong-007
    [Then("^học viên biết phase " + Q + " đang tạm dừng từ " + Q + "$")]
    public void KnowsPaused(string phase, string from) =>
        Assert.Equal((phase, "Paused", (DateOnly?)Date(from)), (LastToday.Phase!.Name, LastToday.Phase.Status, LastToday.Phase.PausedSince));

    // đọc lại trang hôm nay (bước Then sau lệnh dời của Task 6 cũng dùng)
    [Then("^buổi hôm nay của học viên là " + Q + "$")]
    public async Task TodaySessionIs(string session) => Assert.Equal(session, (await myPlan.TodayAsync()).Session?.Name);

    // @BR-f11-hom-nay-lich-dinh-duong-010
    [Then("^buổi kế tiếp là " + Q + " ngày " + Q + "$")]
    public void NextSessionIs(string session, string date) => Assert.Equal(new MyNextSessionDto(session, Date(date)), LastToday.NextSession);

    [Then("^học viên không có buổi kế tiếp$")]
    public void NoNextSession() => Assert.Null(LastToday.NextSession);

    // @BR-f11-hom-nay-lich-dinh-duong-002
    [Then("^học viên biết " + Q + " bắt đầu khi phase hiện tại kết thúc$")]
    public void KnowsWaiting(string phase) =>
        Assert.Equal((phase, true), (LastToday.Upcoming!.Name, LastToday.Upcoming.WaitsForCurrent));

    // @BR-f11-hom-nay-lich-dinh-duong-004
    [Then("^học viên chưa có phase hiện tại và biết coach đang chuẩn bị giáo án$")]
    public void NoCurrentPhase() => Assert.Equal(((MyPhaseDto?)null, (MyUpcomingDto?)null), (LastToday.Phase, LastToday.Upcoming));

    // @BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp không lộ tên, ngày, nội dung
    [Then("^học viên chỉ biết phase " + Q + "$")]
    public void KnowsOnly(string phase)
    {
        Assert.Equal(phase, LastToday.Phase?.Name);
        Assert.Null(LastToday.Upcoming);
        var names = phases.Ids.Keys.Where(n => n != phase).ToList();
        Assert.All(MyPlanApi.Strings(myPlan.Received[^1]), s => Assert.DoesNotContain(s, names));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: phase hiện tại = phase có nội dung, hoặc phase Đã lên lịch khi chưa có phase có nội dung
    [Then("^phase hiện tại của học viên là " + Q + "$")]
    public void CurrentPhaseIs(string phase) => Assert.Equal(phase, LastToday.Phase?.Name ?? LastToday.Upcoming?.Name);

    // ---------- Then: cô lập dữ liệu ----------

    // NFR-f11-hom-nay-lich-dinh-duong-001: phase của học viên khác → 404 phase.not_found (như không tồn tại); dùng cho cả xem (Task 5) và dời (Task 6)
    [Then("^phase đó coi như không tồn tại với học viên " + Q + "$")]
    public async Task PhaseNotFoundFor(string student)
    {
        Assert.True(students.Ids.ContainsKey(student));
        var response = ctx.LastResponse!;
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("phase.not_found", await StudentApi.ErrorCodeAsync(response));
    }

    [Then("^coach bị từ chối$")]
    public void CoachForbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // NFR-f11-hom-nay-lich-dinh-duong-002 @ADR-f11-hom-nay-lich-dinh-duong-007: mọi body học viên nhận (hôm nay + lịch) — so trên chuỗi đã giải mã
    [Then("^dữ liệu học viên nhận không chứa " + Q + ", " + Q + ", " + Q + ", người sửa phiên bản hay thực đơn gốc$")]
    public void NoInternalNotes(string first, string second, string third)
    {
        var strings = myPlan.Received.SelectMany(MyPlanApi.Strings).ToList();
        Assert.Contains(phases.Phase, strings); // đối chứng: đã nhận nội dung phase
        foreach (var hidden in new[] { first, second, third, AcceptanceContext.AdminName })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "updatedBy", "originalMeals", "nextPhaseNote", "internalNote" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }

    // @BR-f14-chinh-hanh-vi-nho-010
    [Then("^ngày nghỉ " + W + " " + Q + " nhắc chỉ tiêu bước " + Q + " và nước " + Q + "$")]
    public void RestDayTargets(string weekday, string date, string steps, string water)
    {
        AssertWeekday(weekday, Date(date));
        var day = myPlan.LastWeek!.Days.Single(d => d.Date == Date(date));
        Assert.Equal(steps, TargetText(day.Targets!.Steps!));
        Assert.Equal(water, $"{TargetText(day.Targets.Water!)} lít");
    }

    // @BR-f14-chinh-hanh-vi-nho-010
    [Then("^ngày nghỉ " + W + " " + Q + " nhắc chỉ tiêu bước " + Q + " và không nhắc nước$")]
    public void RestDayNoWater(string weekday, string date, string steps)
    {
        AssertWeekday(weekday, Date(date));
        var day = myPlan.LastWeek!.Days.Single(d => d.Date == Date(date));
        Assert.Equal(steps, TargetText(day.Targets!.Steps!));
        Assert.Null(day.Targets.Water);
    }
}
