using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F12: buổi "Push" 5 bài theo prototype HvNhatKy (spec §1). Id bài thư viện cố định để so "lần trước" theo bài.</summary>
internal static class TrainingLogFixtures
{
    public static readonly Guid Student = Guid.NewGuid();
    public static readonly Guid PhaseId = Guid.NewGuid();
    public static readonly Guid Incline = Guid.NewGuid();
    public static readonly Guid Shoulder = Guid.NewGuid();
    public static readonly Guid Lateral = Guid.NewGuid();
    public static readonly Guid PecDeck = Guid.NewGuid();
    public static readonly Guid Triceps = Guid.NewGuid();

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public static DateTimeOffset At(DateOnly day, int hour = 8) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

    private static SessionExerciseContent Item(Guid id, string name, PlanDose dose, string? note = null) =>
        new(Guid.NewGuid(), id, new ExerciseSnapshot(name, "Ngực", "Máy", "https://drive.google.com/x"), dose, note);

    public static SessionContent Push(PlanDose? first = null) => new(Guid.NewGuid(), "Push", null, "Ngực + Vai + Tay sau", 75, null, 0,
    [
        Item(Incline, "Incline dumbbell press", first ?? new PlanDose(3, "8-10", "1-2", 120)),
        Item(Shoulder, "Machine shoulder press", new PlanDose(3, "10-12", "1-2", 120)),
        Item(Lateral, "Cable lateral raise", new PlanDose(3, "12-15", "0-1", 60)),
        Item(PecDeck, "Pec deck", new PlanDose(2, "12-15", "0-1", 90), "giữ ngực mở, dừng 1 giây ở điểm co"),
        Item(Triceps, "Overhead cable triceps extension", new PlanDose(3, "10-12", "1-2", 60)),
    ]);

    public static SessionLog Started(DateOnly? date = null, SessionContent? content = null) =>
        SessionLog.Start(Student, PhaseId, date ?? D(11, 23), date ?? D(11, 23), content ?? Push(), At(date ?? D(11, 23)));
}
