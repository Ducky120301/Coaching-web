using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>Một dòng của màn Giáo án.</summary>
public sealed record PhaseListItemDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int Weeks, string Status)
{
    public static PhaseListItemDto From(Phase p) => new(p.Id, p.Name, p.StartDate, p.EndDate, p.Weeks, p.Status.ToString());
}

/// <summary>@BR-f05a-phase-buoi-tap-006: tuần n của phase.</summary>
public sealed record WeekRangeDto(int Number, DateOnly Start, DateOnly End);

/// <summary>
/// Bài trong buổi: bản chụp + liều. Reps/Rir/Rpe là mã gạch nối ("8-10"); web hiển thị "–". Dựng
/// từ SessionExercise (SessionExerciseMapping).
/// </summary>
public sealed record SessionExerciseDto(
    Guid Id,
    int Position,
    Guid ExerciseId,
    string Name,
    string MuscleGroup,
    string Equipment,
    string? VideoUrl,
    int Sets,
    string Reps,
    string Rir,
    string Rpe,
    int RestSeconds,
    string? Note);

/// <summary>Buổi tập. <see cref="Type"/>: mã kiểu buổi ("FULL BODY"…); <see cref="Weekday"/>: 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp.</summary>
public sealed record PhaseSessionDto(
    Guid Id,
    int Position,
    string Name,
    string? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseDto> Exercises)
{
    // @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-022 @BR-f05a-phase-buoi-tap-032: bài trong buổi theo Position, từ bản chụp
    public static PhaseSessionDto From(PhaseSession s) => new(
        s.Id, s.Position, s.Name, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups, s.DurationMinutes,
        s.Note, s.Weekday, SessionExerciseMapping.ToDtos(s.Exercises));
}

/// <summary>Chi tiết phase. <see cref="Version"/>: base64 của rowversion (BR-f05a-phase-buoi-tap-029).</summary>
public sealed record PhaseDetailDto(
    Guid Id,
    Guid StudentId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    int SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    string Status,
    IReadOnlyList<WeekRangeDto> WeekRanges,
    IReadOnlyList<PhaseSessionDto> Sessions,
    string Version)
{
    public static PhaseDetailDto From(Phase p) => new(
        p.Id, p.StudentId, p.Name, p.StartDate, p.EndDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, p.Status.ToString(),
        PhaseCalendar.Weeks(p.StartDate, p.Weeks).Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006
        p.Sessions.OrderBy(s => s.Position).Select(PhaseSessionDto.From).ToList(), // @ADR-f05a-phase-buoi-tap-002
        StudentVersion.Format(p.Version)); // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
}
