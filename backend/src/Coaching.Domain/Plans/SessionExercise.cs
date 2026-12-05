using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Một dòng bài trong buổi. @BR-f05a-phase-buoi-tap-032 @ADR-f05a-phase-buoi-tap-005: giữ ExerciseId gốc + bản chụp bài lúc thêm,
/// không tham chiếu sống tới thư viện. @BR-f05a-phase-buoi-tap-021: cùng bài được lặp trong buổi, mỗi dòng liều/ghi chú riêng.
/// </summary>
public sealed class SessionExercise : Entity<Guid>
{
    public const int NoteMaxLength = 500;

    /// <summary>@BR-f05a-phase-buoi-tap-022: vị trí 1..n trong buổi.</summary>
    public int Position { get; private set; }

    public Guid ExerciseId { get; private set; }

    public ExerciseSnapshot Snapshot { get; private set; } = default!;

    public PlanDose Dose { get; private set; } = default!;

    public string? Note { get; private set; }

    private SessionExercise() { }

    private SessionExercise(Guid id) : base(id) { }

    /// <summary>
    /// Kiểm một dòng gửi lên, chưa ghi gì (Phase kiểm hết mọi dòng rồi mới đổi). Dòng cũ = Id thuộc chính buổi đó, cùng bài, chưa
    /// được dòng khác của lần lưu dùng → giữ bản chụp, liều thiếu lấy liều đang có. Còn lại là dòng mới.
    /// </summary>
    internal static Pending Check(SessionExerciseDraft draft, IReadOnlyDictionary<Guid, SessionExercise> current,
        ISet<Guid> claimed, Func<Guid, ExerciseSnapshot?> snapshotFor, Func<Guid, PlanDose> defaultDoseFor)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var note = CleanNote(draft.Note);

        if (draft.Id is { } id && current.TryGetValue(id, out var existing) && existing.ExerciseId == draft.ExerciseId
            && claimed.Add(id))
            return new Pending(existing, existing.ExerciseId, existing.Snapshot,
                PlanDose.Create(draft.Sets, draft.Reps, draft.Rir, draft.Rpe, draft.RestSeconds, existing.Dose), note);

        // @BR-f05a-phase-buoi-tap-020: bài ẩn / không có / của coach khác → thư viện không trả bản chụp
        var snapshot = snapshotFor(draft.ExerciseId)
            ?? throw new DomainException("plan.exercise_unavailable", "Bài tập không có trong thư viện hoặc đang ẩn.");

        // @BR-f05a-phase-buoi-tap-034: phần liều không gửi lấy từ liều mặc định của bài
        var dose = PlanDose.Create(draft.Sets, draft.Reps, draft.Rir, draft.Rpe, draft.RestSeconds,
            defaultDoseFor(draft.ExerciseId));
        return new Pending(null, draft.ExerciseId, snapshot, dose, note);
    }

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-018 @BR-f05c-nhan-ban-phase-019: chép một dòng bài sang bản nhân bản —
    /// Id mới; giữ bài gốc, bản chụp (KHÔNG chụp lại từ thư viện, bài đang ẩn vẫn giữ), liều, ghi chú, vị trí. Không kiểm lại.
    /// @ADR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-029: giữ ExerciseId nên PhaseExerciseUsage (UsesExerciseAsync) thấy bài
    /// trong bản nhân bản Nháp như mọi phase khác — bài không xoá được khỏi thư viện, không cần đổi code đếm "đang dùng".
    /// </summary>
    internal static SessionExercise CopyOf(SessionExercise source) => new(Guid.CreateVersion7())
    {
        Position = source.Position,
        ExerciseId = source.ExerciseId,
        Snapshot = source.Snapshot,
        Dose = source.Dose,
        Note = source.Note,
    };

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: dòng bài theo bản chụp — dùng lại <paramref name="existing"/> (cùng Id, EF cập nhật tại chỗ) hoặc tạo mới.</summary>
    internal static SessionExercise Restore(SessionExercise? existing, Guid id, SessionExerciseContent content, int position)
    {
        var row = existing ?? new SessionExercise(id);
        row.Position = position;
        row.ExerciseId = content.ExerciseId;
        row.Snapshot = content.Snapshot;
        row.Dose = content.Dose;
        row.Note = content.Note;
        return row;
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: lần DUY NHẤT bản chụp lấy lại dữ liệu từ thư viện — chỉ trường
    /// VideoUrl, chỉ khi bản chụp chưa có video (khi phát hành). Tên, nhóm cơ, dụng cụ giữ nguyên.
    /// </summary>
    internal void FillVideo(string url)
    {
        if (Snapshot.VideoUrl is null)
            Snapshot = Snapshot with { VideoUrl = url };
    }

    // @BR-f05a-phase-buoi-tap-028: không bắt buộc, ≤ 500 ký tự sau trim
    private static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
            return null;
        var trimmed = note.Trim();
        if (trimmed.Length > NoteMaxLength)
            throw new DomainException("plan.note_too_long", $"Ghi chú của bài tối đa {NoteMaxLength} ký tự.");
        return trimmed;
    }

    /// <summary>Dòng đã kiểm hợp lệ, chờ ghi vào buổi.</summary>
    internal sealed record Pending(SessionExercise? Existing, Guid ExerciseId, ExerciseSnapshot Snapshot, PlanDose Dose, string? Note)
    {
        public SessionExercise Apply(int position)
        {
            var row = Existing ?? new SessionExercise(Guid.CreateVersion7()) { ExerciseId = ExerciseId, Snapshot = Snapshot };
            row.Position = position;
            row.Dose = Dose;
            row.Note = Note;
            return row;
        }
    }
}
