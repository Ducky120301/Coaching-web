using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Exercises.Commands;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class SessionExerciseSteps(AcceptanceContext ctx, PlanExerciseApi plans, ExerciseApi exercises, StudentApi coach)
{
    // @BR-f05a-phase-buoi-tap-020
    [Given(@"^thư viện có bài ""([^""]*)"" đang hiện$")]
    public Task LibraryHasVisible(string name) => plans.EnsureExerciseAsync(name);

    // @BR-f05a-phase-buoi-tap-034: "3 sets, 10–12 reps, RIR 1–2, 90s" hoặc "chưa có liều"
    [Given(@"^thư viện có bài ""([^""]*)"" với liều mặc định ""([^""]*)""$")]
    public Task LibraryHasDose(string name, string dose) =>
        exercises.CreateOkAsync(name, "Đùi trước", "Machine", c => WithLibraryDose(c, dose));

    // @BR-f05a-phase-buoi-tap-023 … @BR-f05a-phase-buoi-tap-028 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-033:
    // dòng khởi đầu 4 sets, 6–8, RIR 2, nghỉ 60 giây (khác giá trị các scenario đặt lại)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với bài ""([^""]*)"" trong buổi ""([^""]*)""$")]
    public async Task PhaseWithExercise(string student, string phase, string exercise, string session)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await plans.CreateDraftAsync(student, phase, PlanExerciseApi.NewSession(session, PlanExerciseApi.NewRow(id, 4, "6-8", "2", 60)));
    }

    // @BR-f05a-phase-buoi-tap-021
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" có ""([^""]*)"" (\d+) sets (\S+)$")]
    public async Task PhaseWithDosedExercise(string student, string phase, string session, string exercise, int sets, string reps)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await plans.CreateDraftAsync(student, phase, PlanExerciseApi.NewSession(session, PlanExerciseApi.NewRow(id, sets, reps)));
    }

    // @BR-f05a-phase-buoi-tap-022
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" gồm (""[^""]+""(?:, ""[^""]+"")*)$")]
    public async Task PhaseWithExercises(string student, string phase, string session, string list)
    {
        var rows = new List<SessionExerciseDraft>();
        foreach (var name in StepText.Quoted(list))
            rows.Add(PlanExerciseApi.NewRow(await plans.EnsureExerciseAsync(name, "Ngực")));
        await plans.CreateDraftAsync(student, phase, PlanExerciseApi.NewSession(session, [.. rows]));
    }

    // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034: dòng mới không gửi liều
    [When(@"^coach thêm bài ""([^""]*)"" vào buổi ""([^""]*)""$")]
    public Task AddExercise(string exercise, string session) =>
        plans.TryAppendRowAsync(session, PlanExerciseApi.NewRow(exercises.IdOf(exercise)));

    // @BR-f05a-phase-buoi-tap-021
    [When(@"^coach thêm ""([^""]*)"" (\d+) sets (\S+) vào buổi ""([^""]*)""$")]
    public Task AddDosedExercise(string exercise, int sets, string reps, string session) =>
        plans.TryAppendRowAsync(session, PlanExerciseApi.NewRow(exercises.IdOf(exercise), sets, reps));

    // @BR-f05a-phase-buoi-tap-022
    [When(@"^coach lưu phase với ""([^""]*)"" ở vị trí thứ (\d+) của buổi ""([^""]*)""$")]
    public async Task Move(string exercise, int position, string session)
    {
        var phase = await plans.WithSessionAsync(session);
        await plans.TrySaveAsync(phase, PlanExerciseApi.Drafts(phase, s =>
        {
            var rows = PlanExerciseApi.Ordered(s).ToList();
            if (s.Name == session)
            {
                var moved = rows.First(r => r.Name == exercise);
                rows.Remove(moved);
                rows.Insert(position - 1, moved);
            }
            return rows.Select(PlanExerciseApi.Keep);
        }));
    }

    // @BR-f05a-phase-buoi-tap-023
    [When(@"^coach đặt Sets của ""([^""]*)"" là (\d+)$")]
    public Task SetSets(string exercise, int sets) => plans.TryChangeRowAsync(exercise, r => r with { Sets = sets });

    // @BR-f05a-phase-buoi-tap-024
    [When(@"^coach đặt Reps của ""([^""]*)"" là ""([^""]*)""$")]
    public Task SetReps(string exercise, string reps) => plans.TryChangeRowAsync(exercise, r => r with { Reps = reps });

    // @BR-f05a-phase-buoi-tap-025
    [When(@"^coach đặt RIR của ""([^""]*)"" là ""([^""]*)""$")]
    public Task SetRir(string exercise, string rir) => plans.TryChangeRowAsync(exercise, r => r with { Rir = rir, Rpe = null });

    // @BR-f05a-phase-buoi-tap-027
    [When(@"^coach đặt thời gian nghỉ của ""([^""]*)"" là (\d+) giây$")]
    public Task SetRest(string exercise, int seconds) =>
        plans.TryChangeRowAsync(exercise, r => r with { RestSeconds = seconds });

    // @BR-f05a-phase-buoi-tap-028
    [When(@"^coach ghi chú ""([^""]*)"" cho ""([^""]*)""$")]
    public Task SetNote(string note, string exercise) => plans.TryChangeRowAsync(exercise, r => r with { Note = note });

    // @BR-f05a-phase-buoi-tap-032
    [When(@"^coach sửa bài ""([^""]*)"" trong thư viện thành tên ""([^""]*)"" với link video mới$")]
    public async Task EditLibrary(string name, string newName)
    {
        var response = await exercises.TryUpdateAsync(name,
            c => c with { Name = newName, VideoUrl = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-032
    [When(@"^coach ẩn bài ""([^""]*)"" trong thư viện$")]
    public async Task HideInLibrary(string name) =>
        Assert.Equal(HttpStatusCode.OK, (await exercises.TryHideAsync(name)).StatusCode);

    // @BR-f05a-phase-buoi-tap-020
    [Then(@"^buổi ""([^""]*)"" có bài ""([^""]*)""$")]
    public async Task SessionHas(string session, string exercise)
    {
        AssertSaved();
        Assert.Contains(PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session), r => r.Name == exercise);
    }

    // @BR-f05a-phase-buoi-tap-020
    [Then(@"^bài không được thêm vì bài đang ẩn trong thư viện$")]
    public Task HiddenRejected() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "plan.exercise_unavailable");

    // @BR-f05a-phase-buoi-tap-021
    [Then(@"^buổi ""([^""]*)"" có hai dòng ""([^""]*)"": (\d+) sets (\S+) và (\d+) sets (\S+)$")]
    public async Task HasTwoRows(string session, string exercise, int firstSets, string firstReps, int secondSets, string secondReps)
    {
        AssertSaved();
        var rows = PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session).Where(r => r.Name == exercise);
        Assert.Equal(new[] { $"{firstSets}|{firstReps}", $"{secondSets}|{secondReps}" },
            rows.Select(r => $"{r.Sets}|{PlanExerciseApi.Display(r.Reps)}"));
    }

    // @BR-f05a-phase-buoi-tap-022
    [Then(@"^khi mở lại phase, buổi ""([^""]*)"" có thứ tự (.+)$")]
    public async Task OrderIs(string session, string list)
    {
        AssertSaved();
        var names = PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session).Select(r => r.Name).ToArray();
        Assert.Equal(StepText.Quoted(list).ToArray(), names);
    }

    // @BR-f05a-phase-buoi-tap-023
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có (\d+) sets$")]
    public async Task HasSets(string exercise, string session, int sets) =>
        Assert.Equal(sets, (await SavedRowAsync(exercise, session)).Sets);

    // @BR-f05a-phase-buoi-tap-024
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có Reps ""([^""]*)""$")]
    public async Task HasReps(string exercise, string session, string reps) =>
        Assert.Equal(reps, PlanExerciseApi.Display((await SavedRowAsync(exercise, session)).Reps));

    // @BR-f05a-phase-buoi-tap-025
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có RIR ""([^""]*)""$")]
    public async Task HasRir(string exercise, string session, string rir) =>
        Assert.Equal(rir, PlanExerciseApi.Display((await SavedRowAsync(exercise, session)).Rir));

    // @BR-f05a-phase-buoi-tap-027
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" nghỉ (\d+) giây$")]
    public async Task HasRest(string exercise, string session, int seconds) =>
        Assert.Equal(seconds, (await SavedRowAsync(exercise, session)).RestSeconds);

    // @BR-f05a-phase-buoi-tap-028
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có ghi chú ""([^""]*)""$")]
    public async Task HasNote(string exercise, string session, string note) =>
        Assert.Equal(note, (await SavedRowAsync(exercise, session)).Note);

    // @BR-f05a-phase-buoi-tap-034
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có (\d+) sets, Reps ""([^""]*)"", RIR ""([^""]*)"", nghỉ (\d+) giây$")]
    public async Task HasDose(string exercise, string session, int sets, string reps, string rir, int seconds)
    {
        var row = await SavedRowAsync(exercise, session);
        Assert.Equal(sets, row.Sets);
        Assert.Equal(reps, PlanExerciseApi.Display(row.Reps));
        Assert.Equal(rir, PlanExerciseApi.Display(row.Rir));
        Assert.Equal(seconds, row.RestSeconds);
    }

    // @BR-f05a-phase-buoi-tap-032: tên và link video của bản chụp lúc thêm
    [Then(@"^bài trong buổi ""([^""]*)"" vẫn là ""([^""]*)"" với link video cũ$")]
    public async Task StillSnapshot(string session, string name)
    {
        var row = Assert.Single(PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session));
        Assert.Equal(name, row.Name);
        Assert.Equal(plans.Videos[name], row.VideoUrl);
    }

    // @BR-f05a-phase-buoi-tap-032
    [Then(@"^buổi ""([^""]*)"" vẫn có bài ""([^""]*)""$")]
    public async Task StillHas(string session, string exercise) =>
        Assert.Contains(PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session), r => r.Name == exercise);

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

    private async Task<SessionExerciseDto> SavedRowAsync(string exercise, string session)
    {
        AssertSaved();
        return PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session).First(r => r.Name == exercise);
    }

    private static SaveExerciseCommand WithLibraryDose(SaveExerciseCommand command, string text)
    {
        if (text == "chưa có liều")
            return command;
        var m = Regex.Match(text, @"^(\d+) sets, ([\d–-]+) reps, RIR ([\d–-]+), (\d+)s$");
        Assert.True(m.Success, $"Không đọc được liều \"{text}\".");
        var (repsMin, repsMax) = DoseText.ParseRange(m.Groups[2].Value);
        var (rirMin, rirMax) = DoseText.ParseRange(m.Groups[3].Value);
        return command with
        {
            Sets = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            RepsMin = repsMin,
            RepsMax = repsMax,
            RirMin = rirMin,
            RirMax = rirMax,
            RestSeconds = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
        };
    }
}
