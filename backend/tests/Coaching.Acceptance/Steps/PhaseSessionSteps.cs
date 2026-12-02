using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseSessionSteps(AcceptanceContext ctx, PhaseSessionApi sessions, StudentApi coach, ExerciseApi exercises)
{
    private const string W = PhaseSessionApi.WeekdayPattern;
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private PhaseDetailDto? _viewed;

    // ---------- Given ----------

    // @BR-f05a-phase-buoi-tap-013
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" dài (\d+) tuần$")]
    public Task PhaseOfWeeks(string student, string phase, int weeks) => sessions.CreateDraftAsync(student, phase, weeks);

    // @BR-f05a-phase-buoi-tap-013
    [Given(@"^lịch tuần của phase đó có buổi ""([^""]*)"" " + W + @" và buổi ""([^""]*)"" " + W + "$")]
    public async Task TemplateHasTwo(string first, string firstDay, string second, string secondDay)
    {
        var phase = await sessions.OnlyAsync();
        await SaveOkAsync(phase, [
            PhaseSessionApi.NewSession(first, PhaseSessionApi.Weekday(firstDay)),
            PhaseSessionApi.NewSession(second, PhaseSessionApi.Weekday(secondDay)),
        ]);
    }

    // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 (Task 4 dùng lại): buổi chưa xếp ngày, chưa có bài
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)""$")]
    public Task PhaseWithSession(string student, string phase, string session) =>
        sessions.CreateDraftAsync(student, phase, sessions: [PhaseSessionApi.NewSession(session)]);

    // @BR-f05a-phase-buoi-tap-014
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" và buổi ""([^""]*)""$")]
    public Task PhaseWithTwoSessions(string student, string phase, string first, string second) =>
        sessions.CreateDraftAsync(student, phase,
            sessions: [PhaseSessionApi.NewSession(first), PhaseSessionApi.NewSession(second)]);

    // @BR-f05a-phase-buoi-tap-015
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" vào " + W + "$")]
    public Task PhaseWithScheduledSession(string student, string phase, string session, string day) =>
        sessions.CreateDraftAsync(student, phase,
            sessions: [PhaseSessionApi.NewSession(session, PhaseSessionApi.Weekday(day))]);

    // @BR-f05a-phase-buoi-tap-016
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" (\d+) buổi mỗi tuần với các buổi " + QuotedList + "$")]
    public Task PhaseWithSessions(string student, string phase, int sessionsPerWeek, string list) =>
        sessions.CreateDraftAsync(student, phase, sessionsPerWeek: sessionsPerWeek,
            sessions: StepText.Quoted(list).Select(name => PhaseSessionApi.NewSession(name)).ToList());

    // @BR-f05a-phase-buoi-tap-019: n bài lấy từ thư viện (Task 3 bỏ qua dòng bài; từ Task 4 lưu thật với liều mặc định)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" vào " + W + @" có (\d+) bài$")]
    public async Task PhaseWithScheduledSessionAndExercises(string student, string phase, string session, string day, int count)
    {
        var rows = new List<SessionExerciseDraft>();
        for (var i = 1; i <= count; i++)
        {
            var exercise = await exercises.CreateOkAsync($"{session} bài {i}", "Đùi trước", "Machine");
            rows.Add(new SessionExerciseDraft(null, exercise.Id, null, null, null, null, null, null));
        }
        await sessions.CreateDraftAsync(student, phase,
            sessions: [PhaseSessionApi.NewSession(session, PhaseSessionApi.Weekday(day), exercises: rows)]);
    }

    // ---------- When ----------

    // @BR-f05a-phase-buoi-tap-012
    [When(@"^coach đặt số buổi mỗi tuần của phase đó là (-?\d+)$")]
    public async Task SetSessionsPerWeek(int sessionsPerWeek)
    {
        var phase = await sessions.OnlyAsync();
        await sessions.TrySaveAsync(phase,
            PhaseSessionApi.Ordered(phase).Select(s => PhaseSessionApi.Draft(s, s.Weekday)).ToList(), sessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-013: xem phase (thông tin tuần + lịch tuần mẫu)
    [When(@"^coach xem lịch tập (\d+) tuần của phase ""([^""]*)""$")]
    public async Task ViewWeeks(int weeks, string phase)
    {
        _viewed = await sessions.NamedAsync(phase);
        Assert.Equal(weeks, _viewed.WeekRanges.Count);
    }

    // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015: như web — ô thứ mới nhận buổi, ô cũ của buổi thành ngày nghỉ,
    // buổi đang ở ô mới (nếu có) thành chưa xếp ngày
    [When(@"^coach xếp buổi ""([^""]*)"" (?:vào|sang) " + W + "$")]
    public async Task Move(string session, string day)
    {
        var weekday = PhaseSessionApi.Weekday(day);
        var phase = await sessions.WithSessionAsync(session);
        await sessions.TryScheduleAsync(phase, s => s.Name == session ? weekday : s.Weekday == weekday ? null : s.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-014
    [When(@"^coach lưu lịch tuần có cả ""([^""]*)"" và ""([^""]*)"" vào " + W + "$")]
    public async Task SaveTwoOnOneDay(string first, string second, string day)
    {
        var weekday = PhaseSessionApi.Weekday(day);
        var phase = await sessions.WithSessionAsync(first);
        await sessions.TryScheduleAsync(phase, s => s.Name == first || s.Name == second ? weekday : s.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-015: cùng buổi (cùng Id) gửi hai lần, mỗi lần một thứ
    [When(@"^coach lưu lịch tuần có buổi ""([^""]*)"" vào cả " + W + " và " + W + "$")]
    public async Task SaveOneOnTwoDays(string session, string firstDay, string secondDay)
    {
        var phase = await sessions.WithSessionAsync(session);
        var target = phase.Sessions.Single(s => s.Name == session);
        await sessions.TrySaveAsync(phase, [
            PhaseSessionApi.Draft(target, PhaseSessionApi.Weekday(firstDay)),
            PhaseSessionApi.Draft(target, PhaseSessionApi.Weekday(secondDay)),
            .. PhaseSessionApi.Ordered(phase).Where(s => s.Id != target.Id).Select(s => PhaseSessionApi.Draft(s, s.Weekday)),
        ]);
    }

    // @BR-f05a-phase-buoi-tap-016: các buổi được nêu xếp lần lượt thứ Hai, thứ Ba, …; buổi còn lại chưa xếp ngày
    [When(@"^coach lưu lịch tuần chỉ xếp " + QuotedList + "$")]
    public async Task ScheduleOnly(string list)
    {
        var names = StepText.Quoted(list).ToList();
        var phase = await sessions.WithSessionAsync(names[0]);
        await sessions.TryScheduleAsync(phase, s => names.IndexOf(s.Name) is var i && i >= 0 ? i : (int?)null);
    }

    // @BR-f05a-phase-buoi-tap-016
    [When(@"^coach thêm buổi ""([^""]*)"" chưa có bài vào phase đó$")]
    public Task AddEmptySession(string session) => AppendAsync(PhaseSessionApi.NewSession(session));

    // @BR-f05a-phase-buoi-tap-017
    [When(@"^coach thêm buổi ""([^""]*)"" vào phase đó$")]
    public Task AddSession(string session) => AppendAsync(PhaseSessionApi.NewSession(session));

    // @BR-f05a-phase-buoi-tap-017
    [When(@"^coach thêm một buổi không có tên vào phase đó$")]
    public Task AddUnnamedSession() => AppendAsync(PhaseSessionApi.NewSession(null));

    // @BR-f05a-phase-buoi-tap-018
    [When(@"^coach thêm buổi ""([^""]*)"" kiểu ""([^""]*)"" vào phase đó$")]
    public Task AddTypedSession(string session, string type) => AppendAsync(PhaseSessionApi.NewSession(session, type: type));

    // @BR-f05a-phase-buoi-tap-019: lưu phase không còn buổi đó
    [When(@"^coach xoá buổi ""([^""]*)""$")]
    public async Task RemoveSession(string session)
    {
        var phase = await sessions.WithSessionAsync(session);
        await sessions.TrySaveAsync(phase, PhaseSessionApi.Ordered(phase)
            .Where(s => s.Name != session)
            .Select(s => PhaseSessionApi.Draft(s, s.Weekday))
            .ToList());
    }

    // ---------- Then ----------

    // @BR-f05a-phase-buoi-tap-012
    [Then(@"^phase ""([^""]*)"" có (\d+) buổi mỗi tuần$")]
    public async Task HasSessionsPerWeek(string phase, int sessionsPerWeek)
    {
        AssertSaved();
        Assert.Equal(sessionsPerWeek, (await sessions.NamedAsync(phase)).SessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-012
    [Then("phase không được lưu vì số buổi mỗi tuần phải từ 1 đến 7")]
    public Task RejectedSessionsPerWeek() =>
        coach.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.sessions_per_week_out_of_range");

    // @BR-f05a-phase-buoi-tap-013: mỗi tuần của phase (7 ngày từ ngày bắt đầu + 7×(n−1)) có đúng buổi đó vào đúng thứ đó
    [Then(@"^tuần nào cũng có ""([^""]*)"" vào " + W + @" và ""([^""]*)"" vào " + W + "$")]
    public void EveryWeekHas(string first, string firstDay, string second, string secondDay)
    {
        var phase = _viewed ?? throw new InvalidOperationException("Chưa có bước \"coach xem lịch tập …\".");
        foreach (var week in phase.WeekRanges)
        {
            Assert.Equal(first, SessionOn(phase, week, PhaseSessionApi.Weekday(firstDay)));
            Assert.Equal(second, SessionOn(phase, week, PhaseSessionApi.Weekday(secondDay)));
        }
    }

    // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015
    [Then(@"^" + W + @" của phase ""([^""]*)"" là buổi ""([^""]*)""$")]
    public async Task DayHasSession(string day, string phase, string session)
    {
        AssertSaved();
        var weekday = PhaseSessionApi.Weekday(day);
        Assert.Equal(session, (await sessions.NamedAsync(phase)).Sessions.Single(s => s.Weekday == weekday).Name);
    }

    // @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-019
    [Then(@"^" + W + @" của phase ""([^""]*)"" là ngày nghỉ$")]
    public async Task DayIsOff(string day, string phase)
    {
        var weekday = PhaseSessionApi.Weekday(day);
        Assert.DoesNotContain((await sessions.NamedAsync(phase)).Sessions, s => s.Weekday == weekday);
    }

    // @BR-f05a-phase-buoi-tap-014
    [Then("phase không được lưu vì mỗi thứ chỉ có một buổi")]
    public Task RejectedWeekdayTaken() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "session.weekday_taken");

    // @BR-f05a-phase-buoi-tap-015
    [Then("phase không được lưu vì mỗi buổi chỉ xếp vào một thứ")]
    public Task RejectedDuplicate() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "session.duplicate");

    // @BR-f05a-phase-buoi-tap-017
    [Then("phase không được lưu vì thiếu tên buổi")]
    public Task RejectedNoName() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "session.name_required");

    // @BR-f05a-phase-buoi-tap-016
    [Then(@"^phase ""([^""]*)"" được lưu$")]
    public async Task Saved(string phase)
    {
        AssertSaved();
        Assert.Equal(phase, (await sessions.NamedAsync(phase)).Name);
    }

    // @BR-f05a-phase-buoi-tap-016
    [Then(@"^buổi ""([^""]*)"" là buổi chưa xếp ngày$")]
    public async Task IsUnscheduled(string session) =>
        Assert.Null((await sessions.WithSessionAsync(session)).Sessions.Single(s => s.Name == session).Weekday);

    // @BR-f05a-phase-buoi-tap-016
    [Then(@"^phase ""([^""]*)"" được lưu với buổi ""([^""]*)"" chưa có bài$")]
    public async Task SavedWithEmptySession(string phase, string session)
    {
        AssertSaved();
        Assert.Empty((await sessions.NamedAsync(phase)).Sessions.Single(s => s.Name == session).Exercises);
    }

    // @BR-f05a-phase-buoi-tap-017
    [Then(@"^phase ""([^""]*)"" có buổi ""([^""]*)""$")]
    public async Task HasSession(string phase, string session)
    {
        AssertSaved();
        Assert.Contains((await sessions.NamedAsync(phase)).Sessions, s => s.Name == session);
    }

    // @BR-f05a-phase-buoi-tap-018
    [Then(@"^buổi ""([^""]*)"" có kiểu ""([^""]*)""$")]
    public async Task HasType(string session, string type)
    {
        AssertSaved();
        Assert.Equal(type, (await sessions.WithSessionAsync(session)).Sessions.Single(s => s.Name == session).Type);
    }

    // @BR-f05a-phase-buoi-tap-019
    [Then(@"^phase ""([^""]*)"" không còn buổi ""([^""]*)""$")]
    public async Task HasNoSession(string phase, string session)
    {
        AssertSaved();
        Assert.DoesNotContain((await sessions.NamedAsync(phase)).Sessions, s => s.Name == session);
    }

    // ---------- helpers ----------

    private async Task AppendAsync(SessionDraft draft)
    {
        var phase = await sessions.OnlyAsync();
        await sessions.TrySaveAsync(phase,
            [.. PhaseSessionApi.Ordered(phase).Select(s => PhaseSessionApi.Draft(s, s.Weekday)), draft]);
    }

    private async Task SaveOkAsync(PhaseDetailDto phase, IReadOnlyList<SessionDraft> drafts)
    {
        var response = await sessions.TrySaveAsync(phase, drafts);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

    private static string? SessionOn(PhaseDetailDto phase, WeekRangeDto week, int weekday)
    {
        var day = Enumerable.Range(0, 7).Select(week.Start.AddDays).Single(d => PhaseSession.WeekdayOf(d) == weekday);
        Assert.InRange(day, week.Start, week.End);
        return phase.Sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(day))?.Name;
    }
}
