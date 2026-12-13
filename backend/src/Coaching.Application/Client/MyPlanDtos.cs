using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO RIÊNG phía học viên — không có ghi chú hồ sơ, lý do và mục tiêu phase tiếp theo, thực đơn gốc, lý do / người
// sửa / số bản của phiên bản (NFR-f11-hom-nay-lich-dinh-duong-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd").

/// <summary>Phase có nội dung (Đang chạy / Tạm dừng / Đã kết thúc). EndDate = ngày kết thúc dự kiến (PhaseTimeline); WeekNumber null khi ngoài 1…số tuần.</summary>
public sealed record MyPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks, int SessionsPerWeek,
    string? Goal, string? ScheduleNote, DateOnly? PausedSince, DateOnly? EndedOn, int? WeekNumber);

/// <summary>@BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch — chỉ tên + ngày hẹn; WaitsForCurrent = đã tới hẹn nhưng chờ phase hiện tại kết thúc.</summary>
public sealed record MyUpcomingDto(string Name, DateOnly StartDate, bool WaitsForCurrent);

public sealed record MyStripDayDto(DateOnly Date, string? SessionName, bool IsToday, bool IsPaused);

public sealed record MyWeekStripDto(int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyStripDayDto> Days);

/// <summary>Bài của buổi theo bản chụp (tên, nhóm cơ, dụng cụ, video) + liều (mã "8-10", RIR, RPE = 10 − RIR, nghỉ giây).</summary>
public sealed record MyExerciseDto(string Name, string MuscleGroup, string Equipment, string? VideoUrl, int Sets, string Reps, string Rir,
    string Rpe, int RestSeconds, string? Note);

/// <summary>Buổi của một ngày: Date = ngày tập (đã dời), Origin = ngày gốc. CanMove / MoveTargets do lịch tuần tính (ADR-005); trang hôm nay trả false / [].</summary>
public sealed record MySessionDto(string Name, DateOnly Date, DateOnly Origin, string? Type, string? MuscleGroups, int? DurationMinutes,
    string? Note, IReadOnlyList<MyExerciseDto> Exercises, bool CanMove, IReadOnlyList<DateOnly> MoveTargets);

/// <summary>Kind = "Exact" | "Range" | "AtLeast".</summary>
public sealed record MyTargetDto(string Kind, decimal From, decimal? To);

public sealed record MyTargetsDto(MyTargetDto? Steps, MyTargetDto? Sleep, MyTargetDto? Water, MyTargetDto? Salt);

public sealed record MyMenuSummaryDto(decimal Kcal, decimal Protein);

public sealed record MyNextSessionDto(string Name, DateOnly Date);

/// <summary>GET /api/client/me/today. Phase null = phase hiện tại không có nội dung (chưa có phase / chỉ Đã lên lịch).</summary>
public sealed record MyTodayDto(DateOnly Today, string GreetingName, MyPhaseDto? Phase, MyUpcomingDto? Upcoming, MyWeekStripDto? Week,
    MySessionDto? Session, MyTargetsDto? Targets, MyMenuSummaryDto? Menu, MyNextSessionDto? NextSession);

/// <summary>Một ngày của lịch tuần: IsPaused = ngày phase đang / đã tạm dừng (@BR-f11-hom-nay-lich-dinh-duong-007). Nhiều buổi chỉ khi coach đổi lịch sau khi dời.</summary>
public sealed record MyDayDto(DateOnly Date, bool IsToday, bool IsPaused, IReadOnlyList<MySessionDto> Sessions);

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
        content.Goal, content.ScheduleNote, phase.PausedSince, phase.EndedOn, schedule.WeekOf(schedule.Today));

    /// <summary>Dải các ngày của tuần chứa hôm nay (phase quá hạn: tuần sau tuần cuối vẫn có số); null khi hôm nay chưa tới ngày bắt đầu.</summary>
    public static MyWeekStripDto? Strip(StudentSchedule schedule)
    {
        if (schedule.Timeline.WeekOf(schedule.Today) is not { } number)
            return null;
        var week = schedule.Timeline.WeekRange(number);
        var days = new List<MyStripDayDto>();
        for (var day = week.Start; day <= week.End; day = day.AddDays(1))
            days.Add(new MyStripDayDto(day, schedule.SessionsOn(day).FirstOrDefault()?.Content.Name, day == schedule.Today, schedule.IsPausedOn(day)));
        return new MyWeekStripDto(number, week.Start, week.End, days);
    }

    public static MySessionDto Session(StudentSession session, bool canMove, IReadOnlyList<DateOnly> moveTargets)
    {
        ArgumentNullException.ThrowIfNull(session);
        var content = session.Content;
        return new MySessionDto(content.Name, session.Date, session.Origin, content.Type is { } type ? SessionTypes.ToCode(type) : null,
            content.MuscleGroups, content.DurationMinutes, content.Note, content.Exercises.Select(Exercise).ToList(), canMove, moveTargets);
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
