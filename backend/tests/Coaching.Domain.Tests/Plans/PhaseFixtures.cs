using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F06a: phase dựng sẵn cho test vòng đời (Task 1 tạo; Task 2–5 dùng lại). Mỗi lần gọi là coach/học viên mới.</summary>
internal static class PhaseFixtures
{
    public static readonly ExerciseSnapshot Snapshot =
        new("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=fixture");

    public static Phase Draft(DateOnly start, int weeks = 4, int sessionsPerWeek = 5, string name = "Phase 3", Guid? programId = null) =>
        Phase.CreateDraft(programId ?? Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo(name, start, weeks, sessionsPerWeek, "Recomp · giảm mỡ, tăng cơ", null));

    /// <summary>Thay buổi theo thứ tự; mỗi buổi có <c>Exercises</c> dòng bài (bài thư viện Id mới, bản chụp <see cref="Snapshot"/>).</summary>
    public static Phase WithSessions(Phase phase, params (string Name, int? Weekday, int Exercises)[] sessions)
    {
        phase.ReplaceSessions(
            sessions.Select(s => new SessionDraft(null, s.Name, null, null, null, null, s.Weekday,
                    Enumerable.Range(0, s.Exercises)
                        .Select(_ => new SessionExerciseDraft(null, Guid.NewGuid(), null, null, null, null, null, null))
                        .ToList()))
                .ToList(),
            _ => Snapshot, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>Phase Nháp đủ điều kiện phát hành: 5 buổi Push(T2) Pull(T3) Upper(T5) Legs(T6) Lower(T7), mỗi buổi 1 bài.</summary>
    public static Phase Publishable(DateOnly start, int weeks = 4, string name = "Phase 3", Guid? programId = null) =>
        WithSessions(Draft(start, weeks, 5, name, programId),
            ("Push", 0, 1), ("Pull", 1, 1), ("Upper", 3, 1), ("Legs", 4, 1), ("Lower", 5, 1));
}
