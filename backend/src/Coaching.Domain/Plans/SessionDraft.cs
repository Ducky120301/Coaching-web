namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003: một buổi trong bản lưu nháp gửi trọn phase. <see cref="Id"/> null = buổi mới;
/// <see cref="Type"/> là mã kiểu buổi ("FULL BODY"…); <see cref="Weekday"/> 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp.
/// </summary>
public sealed record SessionDraft(
    Guid? Id,
    string? Name,
    string? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseDraft> Exercises);

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003: một dòng bài trong buổi của bản lưu nháp. <see cref="Id"/> null = dòng mới (server chụp bản từ
/// thư viện); liều để trống = mặc định. Reps/Rir/Rpe là mã ("8-10", "1-2").
/// </summary>
public sealed record SessionExerciseDraft(
    Guid? Id,
    Guid ExerciseId,
    int? Sets,
    string? Reps,
    string? Rir,
    string? Rpe,
    int? RestSeconds,
    string? Note);
