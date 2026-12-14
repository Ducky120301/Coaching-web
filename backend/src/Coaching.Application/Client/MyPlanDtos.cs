using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO RIÊNG phía học viên — không có ghi chú hồ sơ, lý do và mục tiêu phase tiếp theo, thực đơn gốc, lý do / người
// sửa / số bản của phiên bản (NFR-f11-hom-nay-lich-dinh-duong-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd").

/// <summary>Phase có nội dung (Đang chạy / Tạm dừng / Đã kết thúc). EndDate = ngày kết thúc dự kiến (PhaseTimeline); WeekNumber null khi ngoài 1…số tuần; WeekStarts = ngày bắt đầu các tuần xem được (1…VisibleWeeks) theo PhaseTimeline (đã lùi theo ngày tạm dừng).</summary>
public sealed record MyPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks, int SessionsPerWeek,
    string? Goal, string? ScheduleNote, DateOnly? PausedSince, DateOnly? EndedOn, int? WeekNumber, IReadOnlyList<DateOnly> WeekStarts);

/// <summary>@BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch — chỉ tên + ngày hẹn; WaitsForCurrent = đã tới hẹn nhưng chờ phase hiện tại kết thúc.</summary>
public sealed record MyUpcomingDto(string Name, DateOnly StartDate, bool WaitsForCurrent);

/// <summary>@BR-f12-nhat-ky-checkin-043: LogStatus = trạng thái nhật ký của ngày ("Draft" | "Completed" | "Skipped"); null = chưa có nhật ký.</summary>
public sealed record MyStripDayDto(DateOnly Date, string? SessionName, bool IsToday, bool IsPaused, string? LogStatus);

public sealed record MyWeekStripDto(int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyStripDayDto> Days);

/// <summary>Bài của buổi theo bản chụp (tên, nhóm cơ, dụng cụ, video) + liều (mã "8-10", RIR, RPE = 10 − RIR, nghỉ giây).</summary>
public sealed record MyExerciseDto(string Name, string MuscleGroup, string Equipment, string? VideoUrl, int Sets, string Reps, string Rir,
    string Rpe, int RestSeconds, string? Note);

/// <summary>Buổi của một ngày: Date = ngày tập (đã dời), Origin = ngày gốc. CanMove / MoveTargets do lịch tuần tính (ADR-005); trang hôm nay trả false / [].</summary>
public sealed record MySessionDto(string Name, DateOnly Date, DateOnly Origin, string? Type, string? MuscleGroups, int? DurationMinutes,
    string? Note, IReadOnlyList<MyExerciseDto> Exercises, bool CanMove, IReadOnlyList<DateOnly> MoveTargets, string? LogStatus);

/// <summary>Kind = "Exact" | "Range" | "AtLeast".</summary>
public sealed record MyTargetDto(string Kind, decimal From, decimal? To);

public sealed record MyTargetsDto(MyTargetDto? Steps, MyTargetDto? Sleep, MyTargetDto? Water, MyTargetDto? Salt);

public sealed record MyMenuSummaryDto(decimal Kcal, decimal Protein);

public sealed record MyNextSessionDto(string Name, DateOnly Date);

/// <summary>@BR-f12-nhat-ky-checkin-040: việc nhật ký còn thiếu hôm nay. Status = "NotStarted" | "Draft"; Logged / Total = số bài đã ghi / số bài của buổi.</summary>
public sealed record MyLogTodoDto(string SessionName, DateOnly Date, string Status, int Logged, int Total);

/// <summary>@BR-f12-nhat-ky-checkin-040 @BR-f12-nhat-ky-checkin-041: Log null = không còn việc nhật ký; CheckIn true = hôm nay chưa check-in.</summary>
public sealed record MyTodosDto(MyLogTodoDto? Log, bool CheckIn);

/// <summary>@BR-f12-nhat-ky-checkin-042: Today = số bước check-in hôm nay (0 nếu chưa); Min / Remaining / Percent null khi phase không có chỉ tiêu bước.</summary>
public sealed record MyStepsDto(int Today, decimal? Min, decimal? Remaining, int? Percent);

/// <summary>@ADR-f12-nhat-ky-checkin-007: GET /api/client/me/today mở rộng thêm Todos (việc còn thiếu) và Steps (bước chân hôm nay). Phase null = phase hiện tại không có nội dung (chưa có phase / chỉ Đã lên lịch).</summary>
public sealed record MyTodayDto(DateOnly Today, string GreetingName, MyPhaseDto? Phase, MyUpcomingDto? Upcoming, MyWeekStripDto? Week,
    MySessionDto? Session, MyTargetsDto? Targets, MyMenuSummaryDto? Menu, MyNextSessionDto? NextSession, MyTodosDto Todos, MyStepsDto Steps);

/// <summary>
/// Một ngày của lịch tuần: IsPaused = ngày phase đang / đã tạm dừng (@BR-f11-hom-nay-lich-dinh-duong-007). Nhiều buổi chỉ khi coach đổi lịch sau khi dời.
/// @BR-f14-chinh-hanh-vi-nho-010: Targets = chỉ tiêu của phiên bản có hiệu lực vào chính ngày đó; ngày tạm dừng → null.
/// </summary>
public sealed record MyDayDto(DateOnly Date, bool IsToday, bool IsPaused, IReadOnlyList<MySessionDto> Sessions, MyTargetsDto? Targets);

/// <summary>GET /api/client/me/phases/{phaseId}/weeks/{week} — các ngày lịch của tuần (tuần có ngày dừng dài hơn 7 ngày lịch).</summary>
public sealed record MyWeekDto(MyPhaseDto Phase, int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyDayDto> Days);

/// <summary>Dựng DTO học viên từ phase + lịch học viên (Task 5, 8 dùng lại).</summary>
internal static class MyPlanViews
{
    /// <summary>"Phạm Hoàng Quân" → "Quân".</summary>
    public static string GreetingName(string fullName) =>
        fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? string.Empty;

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-005: nội dung hiển thị của phase — phase Đã kết thúc theo ngày kết thúc thực tế, còn lại theo hôm nay.</summary>
    public static PhaseContent ContentShown(StudentSchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var phase = schedule.Phase;
        return schedule.ContentOn(phase.Status == PhaseStatus.Ended && phase.EndedOn is { } ended ? ended : schedule.Today);
    }

    public static MyPhaseDto Phase(Phase phase, PhaseContent content, StudentSchedule schedule) => new(
        phase.Id, content.Name, phase.Status.ToString(), phase.StartDate, schedule.Timeline.EndDate, phase.Weeks, content.SessionsPerWeek,
        content.Goal, content.ScheduleNote, phase.PausedSince, phase.EndedOn, schedule.WeekOf(schedule.Today),
        // @BR-f14-chinh-hanh-vi-nho-004: mốc các tuần xem được (có thể > số tuần dự kiến)
        Enumerable.Range(1, schedule.VisibleWeeks).Select(n => schedule.Week(n).Start).ToList());

    /// <summary>
    /// Dải các ngày của tuần chứa hôm nay (phase quá hạn: tuần sau tuần cuối vẫn có số); null khi hôm nay chưa tới ngày bắt đầu.
    /// @BR-f11-hom-nay-lich-dinh-duong-008: ngày sau hôm nay của tuần quá hạn có buổi theo lịch tuần (StudentSchedule.ExpectedSessionsOn).
    /// </summary>
    public static MyWeekStripDto? Strip(StudentSchedule schedule, IReadOnlyDictionary<DateOnly, SessionLogStatus> statuses)
    {
        if (schedule.Timeline.WeekOf(schedule.Today) is not { } number)
            return null;
        var week = schedule.Timeline.WeekRange(number);
        var days = new List<MyStripDayDto>();
        for (var day = week.Start; day <= week.End; day = day.AddDays(1))
            // @BR-f12-nhat-ky-checkin-043
            days.Add(new MyStripDayDto(day, schedule.ExpectedSessionsOn(day).FirstOrDefault()?.Content.Name, day == schedule.Today, schedule.IsPausedOn(day),
                statuses.TryGetValue(day, out var status) ? status.ToString() : null));
        return new MyWeekStripDto(number, week.Start, week.End, days);
    }

    public static MySessionDto Session(StudentSession session, bool canMove, IReadOnlyList<DateOnly> moveTargets, string? logStatus)
    {
        ArgumentNullException.ThrowIfNull(session);
        var content = session.Content;
        return new MySessionDto(content.Name, session.Date, session.Origin, content.Type is { } type ? SessionTypes.ToCode(type) : null,
            content.MuscleGroups, content.DurationMinutes, content.Note, content.Exercises.Select(Exercise).ToList(), canMove, moveTargets, logStatus);
    }

    public static MyTargetsDto Targets(ActivityTargets targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return new MyTargetsDto(Target(targets.Steps), Target(targets.Sleep), Target(targets.Water), Target(targets.Salt));
    }

    /// <summary>Thực đơn rỗng → null. Món không tính macro góp 0 (MacroAmounts.Of — BR-f05b-thuc-don-chi-tieu-015).</summary>
    public static MyMenuSummaryDto? Menu(PhaseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Meals.Count == 0)
            return null;
        var total = MacroAmounts.Sum(content.Meals.SelectMany(m => m.Items).Select(i => MacroAmounts.Of(i.Snapshot, i.Quantity)));
        return new MyMenuSummaryDto(total.Kcal, total.Protein);
    }

    private static MyExerciseDto Exercise(SessionExerciseContent e) => new(e.Snapshot.Name, e.Snapshot.MuscleGroup, e.Snapshot.Equipment,
        e.Snapshot.VideoUrl, e.Dose.Sets, e.Dose.Reps, e.Dose.Rir, e.Dose.Rpe, e.Dose.RestSeconds, e.Note);

    private static MyTargetDto? Target(ActivityTarget? target) => target is null ? null : new MyTargetDto(target.Kind.ToString(), target.From, target.To);
}

/// <summary>
/// @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023 @ADR-f11-hom-nay-lich-dinh-duong-007: dinh dưỡng của phase hiện tại (có nội dung).
/// Không có thực đơn gốc (ghi chú nội bộ — NFR-f11-hom-nay-lich-dinh-duong-002). Totals null = phase chưa có thực đơn. Phase null = học viên chưa
/// có phase có nội dung.
/// </summary>
public sealed record MyNutritionDto(
    MyNutritionPhaseDto? Phase,
    DateOnly? EffectiveFrom,
    MyTargetDto? Water,
    MyTargetDto? Salt,
    MyMacroDto? Totals,
    IReadOnlyList<MyMealDto> Meals,
    IReadOnlyList<MySupplementDto> Supplements)
{
    public static readonly MyNutritionDto Empty = new(null, null, null, null, null, [], []);
}

public sealed record MyNutritionPhaseDto(Guid Id, string Name, string Status);

/// <summary>kcal / Carb / Fat / Protein chưa làm tròn (web làm tròn khi trình bày — BR-f05b-thuc-don-chi-tieu-018).</summary>
public sealed record MyMacroDto(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    internal static MyMacroDto Of(MacroAmounts a) => new(a.Kcal, a.Carb, a.Fat, a.Protein);
}

public sealed record MyMealDto(string Name, TimeOnly? StartTime, TimeOnly? EndTime, MyMacroDto Totals, IReadOnlyList<MyMealItemDto> Items);

/// <summary>Món: tên + lượng theo đơn vị của bản chụp (FoodUnit); CountsMacro = false → "Không tính vào macro trong ngày".</summary>
public sealed record MyMealItemDto(string Name, decimal Quantity, string Unit, bool CountsMacro);

/// <summary>Group = SupplementGroup; Schedule = SupplementSchedule (TrainingDays | EveryDay).</summary>
public sealed record MySupplementDto(string Name, string? Dose, string Group, string Schedule, string? Timing);

/// <summary>Dựng dinh dưỡng học viên từ nội dung một ngày của phase (Phase.ContentOn — @ADR-f11-hom-nay-lich-dinh-duong-001).</summary>
public static class MyNutritionViews
{
    public static MyNutritionDto From(Phase phase, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        // @BR-f11-hom-nay-lich-dinh-duong-005: phase Đã kết thúc → nội dung ngày kết thúc thực tế; còn lại → hôm nay
        var day = phase.Status == PhaseStatus.Ended && phase.EndedOn is { } ended ? ended : today;
        var content = phase.ContentOn(day);
        var meals = content.Meals.Select(Meal).ToList();
        var targets = MyPlanViews.Targets(content.Targets); // cùng cách dựng chỉ tiêu với trang Hôm nay
        return new MyNutritionDto(
            new MyNutritionPhaseDto(phase.Id, phase.Name, phase.Status.ToString()),
            phase.VersionOn(day)?.EffectiveDate ?? phase.StartDate,
            targets.Water,
            targets.Salt,
            // @BR-f11-hom-nay-lich-dinh-duong-022: tổng các món tính được macro (món không tính macro góp 0); chưa có thực đơn → không có mục tiêu
            content.Meals.Count == 0
                ? null
                : MyMacroDto.Of(MacroAmounts.Sum(content.Meals.SelectMany(m => m.Items).Select(i => MacroAmounts.Of(i.Snapshot, i.Quantity)))),
            meals,
            content.Supplements.Select(Supplement).ToList());
    }

    private static MyMealDto Meal(MealContent meal) => new(
        meal.Name,
        meal.StartTime,
        meal.EndTime,
        MyMacroDto.Of(MacroAmounts.Sum(meal.Items.Select(i => MacroAmounts.Of(i.Snapshot, i.Quantity)))),
        meal.Items.Select(i => new MyMealItemDto(i.Snapshot.Name, i.Quantity, i.Snapshot.Unit.ToString(), i.Snapshot.Nutrition is not null)).ToList());

    // @BR-f11-hom-nay-lich-dinh-duong-023: ngày dùng suy ra từ nhóm (SupplementGroups.ScheduleOf)
    private static MySupplementDto Supplement(SupplementContent s) =>
        new(s.Name, s.Dose, s.Group.ToString(), SupplementGroups.ScheduleOf(s.Group).ToString(), s.Timing);
}
