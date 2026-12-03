using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>Một dòng của màn Giáo án.</summary>
public sealed record PhaseListItemDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int Weeks, string Status)
{
    public static PhaseListItemDto From(Phase p) => new(p.Id, p.Name, p.StartDate, p.EndDate, p.Weeks, p.Status.ToString());
}

/// <summary>
/// @ADR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-001: một dòng kết quả tìm phase nguồn (danh sách phẳng, mọi học viên của
/// coach). Status = tên <see cref="PhaseStatus"/> như <see cref="PhaseListItemDto"/>.
/// </summary>
public sealed record PhaseSearchItemDto(Guid PhaseId, string PhaseName, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks,
    Guid StudentId, string StudentName);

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

/// <summary>kcal/Carb/Fat/Protein, chưa làm tròn (@BR-f05b-thuc-don-chi-tieu-018 — web làm tròn khi trình bày).</summary>
public sealed record MacroDto(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    public static readonly MacroDto Zero = new(0, 0, 0, 0);

    public static MacroDto From(MacroAmounts a) => new(a.Kcal, a.Carb, a.Fat, a.Protein);
}

/// <summary>
/// Món trong bữa = bản chụp thực phẩm + lượng (@ADR-f05b-thuc-don-chi-tieu-003). <see cref="Group"/>/<see cref="Unit"/> là tên enum
/// ("Protein", "Gram"…); <see cref="Per"/> = số liệu trên 100g / 1 đơn vị, null = không tính macro.
/// </summary>
public sealed record MealItemDto(
    Guid Id,
    int Position,
    Guid FoodId,
    Guid? OriginalItemId,
    string Name,
    string Group,
    string Unit,
    decimal Quantity,
    MacroDto? Per,
    MacroDto Amounts,
    bool DiffersFromOriginal);

/// <summary>Bữa. Giờ "HH:mm" hoặc null (@BR-f05b-thuc-don-chi-tieu-003).</summary>
public sealed record MealDto(
    Guid Id,
    int Position,
    string Name,
    string? StartTime,
    string? EndTime,
    Guid? OriginalMealId,
    bool DiffersFromOriginal,
    MacroDto Totals,
    IReadOnlyList<MealItemDto> Items);

/// <summary>@BR-f05b-thuc-don-chi-tieu-001: thực đơn duy nhất của phase; <see cref="Totals"/> = tổng ngày.</summary>
public sealed record MenuDto(IReadOnlyList<MealDto> Meals, MacroDto Totals);

/// <summary>
/// Thực phẩm bổ sung. <see cref="Group"/>: "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient"; <see cref="Schedule"/>: "TrainingDays"|"EveryDay"
/// (@BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033).
/// </summary>
public sealed record SupplementDto(int Position, string Name, string? Dose, string Group, string? Timing, string Schedule)
{
    public static SupplementDto From(PhaseSupplement s) =>
        new(s.Position, s.Name, s.Dose, s.Group.ToString(), s.Timing, s.Schedule.ToString());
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
    string Version,
    MenuDto Menu,
    MenuDto? OriginalMenu, // @BR-f05b-thuc-don-chi-tieu-026 @BR-f05b-thuc-don-chi-tieu-027: null = chưa chốt
    IReadOnlyList<SupplementDto> Supplements, // @BR-f05b-thuc-don-chi-tieu-034: theo Position
    TargetsDto Targets,
    IReadOnlyList<CheckInMetricDto> CheckInMetrics)
{
    public static PhaseDetailDto From(Phase p) => new(
        p.Id, p.StudentId, p.Name, p.StartDate, p.EndDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, p.Status.ToString(),
        PhaseCalendar.Weeks(p.StartDate, p.Weeks).Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006
        p.Sessions.OrderBy(s => s.Position).Select(PhaseSessionDto.From).ToList(), // @ADR-f05a-phase-buoi-tap-002
        StudentVersion.Format(p.Version), // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
        MenuMapping.ToMenu(p), // @ADR-f05b-thuc-don-chi-tieu-002
        MenuMapping.ToOriginalMenu(p),
        p.Supplements.Select(SupplementDto.From).ToList(),
        TargetsDto.Of(p.Targets), // @ADR-f05b-thuc-don-chi-tieu-009
        CheckInMetricDto.ListFrom(p.CheckInMetrics)); // @ADR-f05b-thuc-don-chi-tieu-010
}

/// <summary>@ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu — Kind "Exact" | "Range" | "AtLeast"; To null khi không phải khoảng.</summary>
public sealed record TargetDto(string Kind, decimal From, decimal? To)
{
    public static TargetDto? Of(ActivityTarget? target) =>
        target is null ? null : new TargetDto(target.Kind.ToString(), target.From, target.To);
}

/// <summary>@BR-f05b-thuc-don-chi-tieu-035: chỉ tiêu hoạt động; null = chưa đặt.</summary>
public sealed record TargetsDto(TargetDto? Steps, TargetDto? Sleep, TargetDto? Water, TargetDto? Salt, string? Weight)
{
    public static TargetsDto Of(ActivityTargets t) =>
        new(TargetDto.Of(t.Steps), TargetDto.Of(t.Sleep), TargetDto.Of(t.Water), TargetDto.Of(t.Salt), t.Weight);
}

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: chỉ số check-in đã chọn — Code
/// "Weight"…, Frequency "Daily" | "Weekly"; theo thứ tự cố định Cân nặng, Bước, Ngủ, Tuân thủ, Vòng eo.
/// </summary>
public sealed record CheckInMetricDto(string Code, string Frequency)
{
    public static IReadOnlyList<CheckInMetricDto> ListFrom(CheckInMetric metrics) =>
        CheckInMetrics.Order.Where(m => metrics.HasFlag(m))
            .Select(m => new CheckInMetricDto(m.ToString(), CheckInMetrics.FrequencyOf(m).ToString()))
            .ToList();
}
