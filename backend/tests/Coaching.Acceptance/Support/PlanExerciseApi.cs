using Coaching.Application.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Dòng bài trong buổi của phase nháp (F05a Task 4/5), dựng trên <see cref="PhaseSessionApi"/> (tìm phase, lưu PUT — lưu ghi đè
/// ctx.LastResponse) và <see cref="ExerciseApi"/> (thư viện của scenario).
/// </summary>
public sealed class PlanExerciseApi(PhaseSessionApi sessions, ExerciseApi exercises)
{
    /// <summary>Link video lúc tạo bài trong scenario — BR-f05a-phase-buoi-tap-032 so "link video cũ".</summary>
    public Dictionary<string, string> Videos { get; } = new();

    public async Task<Guid> EnsureExerciseAsync(string name, string muscleGroup = "Đùi trước", string equipment = "Machine")
    {
        if (exercises.Ids.TryGetValue(name, out var id))
            return id;
        var video = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}";
        var created = await exercises.CreateOkAsync(name, muscleGroup, equipment, c => c with { VideoUrl = video });
        Videos[name] = video;
        return created.Id;
    }

    public Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, params SessionDraft[] drafts) =>
        sessions.CreateDraftAsync(student, phase, sessions: drafts);

    public Task<PhaseDetailDto> WithSessionAsync(string session) => sessions.WithSessionAsync(session);

    public async Task<PhaseDetailDto> WithExerciseAsync(string exercise) =>
        (await sessions.AllAsync()).Single(p => p.Sessions.Any(s => s.Exercises.Any(e => e.Name == exercise)));

    public Task<HttpResponseMessage> TrySaveAsync(PhaseDetailDto phase, IReadOnlyList<SessionDraft> drafts) =>
        sessions.TrySaveAsync(phase, drafts);

    public static SessionExerciseDraft NewRow(Guid exerciseId, int? sets = null, string? reps = null, string? rir = null,
        int? rest = null) => new(null, exerciseId, sets, reps, rir, null, rest, null);

    public static SessionDraft NewSession(string name, params SessionExerciseDraft[] rows) =>
        PhaseSessionApi.NewSession(name, exercises: rows);

    public static IReadOnlyList<SessionExerciseDto> Ordered(PhaseSessionDto session) =>
        session.Exercises.OrderBy(e => e.Position).ToList();

    public static IReadOnlyList<SessionExerciseDto> Rows(PhaseDetailDto phase, string session) =>
        Ordered(phase.Sessions.Single(s => s.Name == session));

    /// <summary>Dòng hiện có giữ Id (dòng cũ giữ bản chụp — BR-f05a-phase-buoi-tap-032); chỉ gửi RIR.</summary>
    public static SessionExerciseDraft Keep(SessionExerciseDto row) =>
        new(row.Id, row.ExerciseId, row.Sets, row.Reps, row.Rir, null, row.RestSeconds, row.Note);

    /// <summary>Buổi hiện có (giữ Id, thứ); <paramref name="rowsOf"/> quyết định dòng của từng buổi (mặc định: giữ nguyên).</summary>
    public static IReadOnlyList<SessionDraft> Drafts(PhaseDetailDto phase,
        Func<PhaseSessionDto, IEnumerable<SessionExerciseDraft>>? rowsOf = null) => PhaseSessionApi.Ordered(phase)
        .Select(s => PhaseSessionApi.Draft(s, s.Weekday) with { Exercises = (rowsOf?.Invoke(s) ?? Ordered(s).Select(Keep)).ToList() })
        .ToList();

    /// <summary>Lưu phase có buổi <paramref name="session"/> với <paramref name="row"/> thêm vào cuối buổi đó.</summary>
    public async Task<HttpResponseMessage> TryAppendRowAsync(string session, SessionExerciseDraft row)
    {
        var phase = await WithSessionAsync(session);
        return await TrySaveAsync(phase, Drafts(phase, s => s.Name == session
            ? Ordered(s).Select(Keep).Append(row)
            : Ordered(s).Select(Keep)));
    }

    /// <summary>Lưu phase chứa bài <paramref name="exercise"/>, đổi dòng đầu tiên của bài đó bằng <paramref name="change"/>.</summary>
    public async Task<HttpResponseMessage> TryChangeRowAsync(string exercise, Func<SessionExerciseDraft, SessionExerciseDraft> change)
    {
        var phase = await WithExerciseAsync(exercise);
        var changed = false;
        return await TrySaveAsync(phase, Drafts(phase, s => Ordered(s).Select(row =>
        {
            var draft = Keep(row);
            if (changed || row.Name != exercise)
                return draft;
            changed = true;
            return change(draft);
        })));
    }

    /// <summary>Mã API ("8-10") → chữ trong living doc ("8–10").</summary>
    public static string Display(string code) => code.Replace('-', '–');
}
