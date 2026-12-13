using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f12-nhat-ky-checkin-001 @BR-f12-nhat-ky-checkin-007: một bài của nhật ký — bản chụp chỉ tiêu (bài, set, reps, RIR, nghỉ, ghi chú coach) lúc
/// nhật ký được tạo, kèm RIR thực tế và ghi chú của học viên (Task 2). Không có navigation set: set của bài = SessionLog.SetsOf(this) (ADR-002).
/// </summary>
public sealed class ExerciseLog : Entity<Guid>
{
    public const int ExerciseNameMaxLength = 100;

    public int Slot { get; private set; }

    public Guid ExerciseId { get; private set; }

    public string ExerciseName { get; private set; } = default!;

    public string? VideoUrl { get; private set; }

    public int PlannedSets { get; private set; }

    public string PlannedReps { get; private set; } = default!;

    public string PlannedRir { get; private set; } = default!;

    public int RestSeconds { get; private set; }

    public string? CoachNote { get; private set; }

    private ExerciseLog() { }

    private ExerciseLog(Guid id) : base(id) { }

    internal static ExerciseLog Snapshot(int slot, SessionExerciseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var name = content.Snapshot.Name.Trim();
        return new ExerciseLog(Guid.CreateVersion7())
        {
            Slot = slot,
            ExerciseId = content.ExerciseId,
            ExerciseName = name.Length > ExerciseNameMaxLength ? name[..ExerciseNameMaxLength] : name,
            VideoUrl = content.Snapshot.VideoUrl,
            PlannedSets = content.Dose.Sets,
            PlannedReps = content.Dose.Reps,
            PlannedRir = content.Dose.Rir,
            RestSeconds = content.Dose.RestSeconds,
            CoachNote = content.Note,
        };
    }
}
