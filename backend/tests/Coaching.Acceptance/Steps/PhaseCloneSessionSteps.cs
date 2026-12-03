using System.Net;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Nhân bản phase — buổi, lịch tuần mẫu, bài + liều, bản chụp bài, độc lập, bài đang dùng (F05c Task 2).</summary>
[Binding]
public sealed class PhaseCloneSessionSteps(
    AcceptanceContext ctx,
    StudentApi students,
    PhaseApi phases,
    PhaseCloneApi clones,
    PlanExerciseApi plans,
    ExerciseApi exercises,
    PhaseSessionApi sessions)
{
    private const string Q = @"""([^""]*)""";
    private const string Day = "(" + PlanText.WeekdayPattern + ")";
    private const string Dosed = Q + @" (\d+) sets (\S+) reps RIR (\S+) nghỉ (\d+) giây ghi chú " + Q + ", rồi " + Q + @" (\d+) sets (\S+) reps";

    /// <summary>BR-f05c-nhan-ban-phase-018: hai liều khác nhau của cùng một bài (Sets, Reps, RIR, nghỉ).</summary>
    private static readonly (int Sets, string Reps, string Rir, int RestSeconds)[] TwoDoses = [(3, "5-6", "1-2", 180), (2, "12-15", "2-3", 90)];

    private (string Student, int Sets)? _edited;

    /// <summary>"6–8" trong living doc → mã "6-8" của API.</summary>
    private static string Code(string text) => text.Replace('–', '-');

    private void AssertCloned() => Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);

    /// <summary>Phase nguồn (16/11/2026, 4 tuần, 4 buổi) qua PhaseApi — có trong PhaseApi.Ids, là "phase đó" — rồi lưu buổi.</summary>
    private async Task SourceAsync(string student, string phase, IReadOnlyList<SessionDraft> drafts)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase));
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = drafts });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<IReadOnlyList<SessionExerciseDto>> CloneRowsAsync(string student, string session) =>
        PlanExerciseApi.Ordered(await clones.CloneSessionAsync(student, session));

    // ---- BR-016 ----

    // @BR-f05c-nhan-ban-phase-016: "Push" (PUSH), … — nhóm cơ "Nhóm cơ {tên}", thời lượng 45/60/75 xoay vòng, ghi chú "Ghi chú {tên}"
    [Given("^học viên " + Q + " có phase nháp " + Q
        + " với các buổi (.+) theo thứ tự đó, mỗi buổi có nhóm cơ chính, thời lượng dự kiến và ghi chú$")]
    public Task DraftWithSessions(string student, string phase, string list)
    {
        int[] durations = [45, 60, 75];
        var drafts = Regex.Matches(list, @"""([^""]+)"" \(([^)]+)\)")
            .Select((m, i) => new SessionDraft(null, m.Groups[1].Value, m.Groups[2].Value, $"Nhóm cơ {m.Groups[1].Value}",
                durations[i % durations.Length], $"Ghi chú {m.Groups[1].Value}", null, []))
            .ToList();
        Assert.NotEmpty(drafts);
        return SourceAsync(student, phase, drafts);
    }

    // @BR-f05c-nhan-ban-phase-016: đủ buổi, đúng thứ tự, cùng kiểu, nhóm cơ, thời lượng, ghi chú với nguồn
    [Then("^phase nháp của học viên " + Q + @" có (\d+) buổi (.+) theo thứ tự đó với cùng kiểu buổi, nhóm cơ chính, thời lượng dự kiến và ghi chú$")]
    public async Task CloneHasSessions(string student, int count, string list)
    {
        AssertCloned();
        var clone = PhaseSessionApi.Ordered(await clones.CloneOfAsync(student));
        var source = PhaseSessionApi.Ordered(await phases.GetAsync(phases.Phase));
        Assert.Equal(count, clone.Count);
        Assert.Equal(StepText.Quoted(list), clone.Select(s => s.Name));
        Assert.Equal(source.Select(s => (s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note)),
            clone.Select(s => (s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note)));
        Assert.All(clone, s => Assert.NotNull(s.Note));
    }

    // ---- BR-017 ----

    // @BR-f05c-nhan-ban-phase-017: "Push" thứ Hai, "Pull" thứ Ba, "Legs" thứ Sáu và "Upper" chưa xếp ngày
    [Given("^học viên " + Q + " có phase nháp " + Q + " với (.+) và " + Q + " chưa xếp ngày$")]
    public Task DraftWithSchedule(string student, string phase, string scheduled, string unscheduled)
    {
        var drafts = Regex.Matches(scheduled, @"""([^""]+)"" " + Day)
            .Select(m => PhaseSessionApi.NewSession(m.Groups[1].Value, PlanText.Weekday(m.Groups[2].Value)))
            .Append(PhaseSessionApi.NewSession(unscheduled))
            .ToList();
        Assert.True(drafts.Count > 1, $"Không đọc được lịch tuần \"{scheduled}\".");
        return SourceAsync(student, phase, drafts);
    }

    // @BR-f05c-nhan-ban-phase-017
    [Then("^lịch tuần của phase nháp của học viên " + Q + " có (.+) và " + Q + " chưa xếp ngày$")]
    public async Task CloneHasSchedule(string student, string scheduled, string unscheduled)
    {
        AssertCloned();
        var clone = await clones.CloneOfAsync(student);
        var expected = Regex.Matches(scheduled, @"""([^""]+)"" " + Day).ToList();
        Assert.NotEmpty(expected);
        foreach (var m in expected)
            Assert.Equal(PlanText.Weekday(m.Groups[2].Value), clone.Sessions.Single(s => s.Name == m.Groups[1].Value).Weekday);
        Assert.Null(clone.Sessions.Single(s => s.Name == unscheduled).Weekday);
        Assert.Equal(expected.Count + 1, clone.Sessions.Count);
    }

    // ---- BR-018 ----

    // @BR-f05c-nhan-ban-phase-018: hai bài theo thứ tự, bài đầu đủ liều + ghi chú, bài sau Sets + Reps (phần còn lại mặc định)
    [Given("^học viên " + Q + " có phase nháp " + Q + " với buổi " + Q + " gồm " + Dosed + "$")]
    public async Task DraftWithDosedRows(string student, string phase, string session, string first, int sets1, string reps1,
        string rir1, int rest1, string note1, string second, int sets2, string reps2)
    {
        var firstId = await plans.EnsureExerciseAsync(first);
        var secondId = await plans.EnsureExerciseAsync(second);
        await SourceAsync(student, phase,
        [
            PlanExerciseApi.NewSession(session,
                PlanExerciseApi.NewRow(firstId, sets1, Code(reps1), Code(rir1), rest1) with { Note = note1 },
                PlanExerciseApi.NewRow(secondId, sets2, Code(reps2))),
        ]);
    }

    // @BR-f05c-nhan-ban-phase-018: cùng bài, cùng thứ tự, cùng liều + ghi chú (so cả với dòng của nguồn)
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có " + Dosed + "$")]
    public async Task CloneHasDosedRows(string session, string student, string first, int sets1, string reps1, string rir1,
        int rest1, string note1, string second, int sets2, string reps2)
    {
        AssertCloned();
        var rows = await CloneRowsAsync(student, session);
        Assert.Equal(2, rows.Count);
        Assert.Equal((first, sets1, Code(reps1), Code(rir1), rest1, note1),
            (rows[0].Name, rows[0].Sets, rows[0].Reps, rows[0].Rir, rows[0].RestSeconds, rows[0].Note));
        Assert.Equal((second, sets2, Code(reps2)), (rows[1].Name, rows[1].Sets, rows[1].Reps));
        var source = PlanExerciseApi.Rows(await phases.GetAsync(phases.Phase), session);
        Assert.Equal(source.Select(r => (r.Position, r.ExerciseId, r.Sets, r.Reps, r.Rir, r.Rpe, r.RestSeconds, r.Note)),
            rows.Select(r => (r.Position, r.ExerciseId, r.Sets, r.Reps, r.Rir, r.Rpe, r.RestSeconds, r.Note)));
    }

    // @BR-f05c-nhan-ban-phase-018: cùng bài hai dòng, liều khác nhau (TwoDoses)
    [Given("^học viên " + Q + " có phase nháp " + Q + " với buổi " + Q + " có bài " + Q + " hai lần với liều khác nhau$")]
    public async Task DraftWithRepeatedExercise(string student, string phase, string session, string exercise)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await SourceAsync(student, phase,
        [
            PlanExerciseApi.NewSession(session,
                [.. TwoDoses.Select(d => PlanExerciseApi.NewRow(id, d.Sets, d.Reps, d.Rir, d.RestSeconds))]),
        ]);
    }

    // @BR-f05c-nhan-ban-phase-018
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có bài " + Q + " hai lần với đúng hai liều đó$")]
    public async Task CloneHasRepeatedExercise(string session, string student, string exercise)
    {
        AssertCloned();
        var rows = (await CloneRowsAsync(student, session)).Where(r => r.Name == exercise).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(TwoDoses, rows.Select(r => (r.Sets, r.Reps, r.Rir, r.RestSeconds)));
    }
    // ---- BR-019 ----

    // @BR-f05c-nhan-ban-phase-019: thư viện đổi tên + link video SAU khi bài đã vào phase nguồn
    [Given("^sau đó coach đã sửa bài " + Q + " trong thư viện thành tên " + Q + " với link video mới$")]
    public async Task LibraryEdited(string name, string newName)
    {
        var response = await exercises.TryUpdateAsync(name,
            c => c with { Name = newName, VideoUrl = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05c-nhan-ban-phase-019 (OQ-06): bài trong phase nguồn bị ẩn trước khi nhân bản
    [Given("^bài " + Q + " đang ẩn trong thư viện$")]
    public async Task LibraryHidden(string name) =>
        Assert.Equal(HttpStatusCode.OK, (await exercises.TryHideAsync(name)).StatusCode);

    // @BR-f05c-nhan-ban-phase-019: bản chụp cũ (tên, nhóm cơ, dụng cụ, link video lúc thêm), khác bài hiện tại trong thư viện
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có bài " + Q + " với link video cũ$")]
    public async Task CloneKeepsSnapshot(string session, string student, string exercise)
    {
        AssertCloned();
        var row = Assert.Single(await CloneRowsAsync(student, session), r => r.Name == exercise);
        Assert.Equal((plans.Videos[exercise], "Đùi trước", "Machine"), (row.VideoUrl, row.MuscleGroup, row.Equipment));
        var library = await exercises.GetAsync(exercise);   // Ids giữ khoá tên cũ → bài đã đổi tên
        Assert.Equal(library.Id, row.ExerciseId);
        Assert.NotEqual(library.Name, row.Name);
        Assert.NotEqual(library.VideoUrl, row.VideoUrl);
    }

    // @BR-f05c-nhan-ban-phase-019: bài đang ẩn vẫn có trong bản (không bị từ chối, không bị bỏ)
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có bài " + Q + "$")]
    public async Task CloneHasExercise(string session, string student, string exercise)
    {
        AssertCloned();
        Assert.Contains(await CloneRowsAsync(student, session), r => r.Name == exercise && r.ExerciseId == exercises.IdOf(exercise));
    }

    // ---- BR-027 ----

    // @BR-f05c-nhan-ban-phase-027
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với bài " + Q + @" (\d+) sets trong buổi " + Q + "$")]
    public async Task DraftWithSets(string student, string phase, string exercise, int sets, string session)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await SourceAsync(student, phase, [PlanExerciseApi.NewSession(session, PlanExerciseApi.NewRow(id, sets))]);
    }

    // @BR-f05c-nhan-ban-phase-027: hai bản nhân bản từ cùng "phase đó"
    [Given("^coach đã nhân bản phase đó cho học viên " + Q + ", rồi nhân bản lần nữa cho học viên " + Q + "$")]
    public async Task ClonedTwice(string first, string second)
    {
        var source = await clones.ThatSourceAsync();
        await clones.CloneOkAsync(source, first);
        await clones.CloneOkAsync(source, second);
    }

    // @BR-f05c-nhan-ban-phase-027: lưu bản của học viên (PUT trọn buổi, giữ Id) với Sets mới cho mọi dòng của bài
    [When("^coach đổi " + Q + " trong bản của học viên " + Q + @" thành (\d+) sets$")]
    public async Task ChangeSetsInClone(string exercise, string student, int sets)
    {
        var drafts = PlanExerciseApi.Drafts(await clones.CloneOfAsync(student), s => PlanExerciseApi.Ordered(s)
            .Select(r => r.Name == exercise ? PlanExerciseApi.Keep(r) with { Sets = sets } : PlanExerciseApi.Keep(r)));
        await clones.TrySaveCloneAsync(student, c => c with { Sessions = drafts });
        _edited = (student, sets);
    }

    // @BR-f05c-nhan-ban-phase-027: bản đã sửa có liều mới; bản khác và nguồn giữ liều cũ
    [Then("^" + Q + " trong bản của học viên " + Q + " và trong phase của học viên " + Q + @" vẫn là (\d+) sets$")]
    public async Task OthersStillHaveSets(string exercise, string otherClone, string owner, int sets)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var (edited, newSets) = _edited ?? throw new InvalidOperationException("Scenario chưa sửa bản nhân bản nào.");
        static int SetsOf(PhaseDetailDto phase, string exercise) =>
            phase.Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == exercise).Sets;

        Assert.Equal(newSets, SetsOf(await clones.CloneOfAsync(edited), exercise));
        Assert.Equal(sets, SetsOf(await clones.CloneOfAsync(otherClone), exercise));
        var source = await phases.GetAsync(phases.Phase);
        Assert.Equal(students.Ids[owner], source.StudentId);
        Assert.Equal(sets, SetsOf(source, exercise));
    }

    // ---- BR-029 ----

    // @BR-f05c-nhan-ban-phase-029 (Task 3 dùng lại cho BR-028): nhân bản "phase đó" rồi xoá nguồn
    [Given("^coach đã nhân bản phase đó cho học viên " + Q + ", rồi xoá phase " + Q + " của học viên " + Q + "$")]
    public async Task ClonedThenSourceDeleted(string target, string phase, string owner)
    {
        var source = await clones.ThatSourceAsync();
        Assert.Equal(phase, source);
        Assert.True(students.Ids.ContainsKey(owner), $"Scenario chưa có học viên \"{owner}\".");
        await clones.CloneOkAsync(source, target);
        await clones.DeleteSourceAsync(phase);
    }

    // @BR-f05c-nhan-ban-phase-029: tiền đề — bài chỉ có ở phase nguồn và bản nhân bản của scenario
    [Given("^đó là hai phase duy nhất có bài " + Q + "$")]
    public async Task OnlyTwoPhasesWith(string exercise)
    {
        var id = exercises.IdOf(exercise);
        var withExercise = (await sessions.AllAsync())
            .Where(p => p.Sessions.Any(s => s.Exercises.Any(e => e.ExerciseId == id)))
            .Select(p => p.Id)
            .Order();
        var expected = clones.Clones.Values.Append(await clones.SourceIdAsync(await clones.ThatSourceAsync())).Order();
        Assert.Equal(expected, withExercise);
        Assert.Equal(2, withExercise.Count());
    }

    // @BR-f05c-nhan-ban-phase-029: xoá phase nguồn và bản nhân bản (đều Nháp)
    [Given("^coach đã xoá cả hai phase đó$")]
    public async Task BothDeleted()
    {
        await clones.DeleteSourceAsync(await clones.ThatSourceAsync());
        await clones.DeleteClonesAsync();
    }
}
