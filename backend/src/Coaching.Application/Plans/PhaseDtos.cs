using Coaching.Application.Abstractions;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// Một dòng của màn Giáo án. @BR-f06a-phat-hanh-vong-doi-020: <see cref="EndedOn"/> = ngày kết thúc thực tế (null trừ khi Ended);
/// <see cref="EndedWeeks"/> = số tuần đã chạy tới ngày đó (<see cref="Phase.EndedWeeks"/>).
/// </summary>
public sealed record PhaseListItemDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int Weeks, string Status,
    DateOnly? EndedOn = null, int? EndedWeeks = null)
{
    public static PhaseListItemDto From(Phase p) =>
        new(p.Id, p.Name, p.StartDate, p.EndDate, p.Weeks, p.Status.ToString(), p.EndedOn, p.EndedWeeks);
}

/// <summary>
/// @ADR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-001: một dòng kết quả tìm phase nguồn (danh sách phẳng, mọi học viên của
/// coach). Status = tên <see cref="PhaseStatus"/> như <see cref="PhaseListItemDto"/>.
/// </summary>
public sealed record PhaseSearchItemDto(Guid PhaseId, string PhaseName, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks,
    Guid StudentId, string StudentName);

/// <summary>@BR-f05a-phase-buoi-tap-006: tuần n của phase.</summary>
public sealed record WeekRangeDto(int Number, DateOnly Start, DateOnly End, int PausedDays = 0); // @BR-f10-chuyen-phase-021: tuần vẫn đủ 7 ngày tập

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

/// <summary>@ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-023: bản đang áp dụng (null = phase chưa có phiên bản).</summary>
public sealed record PhaseVersionMetaDto(int Number, DateOnly EffectiveDate);

/// <summary>@BR-f06b-phien-ban-giao-an-012 @BR-f06b-phien-ban-giao-an-013: bản chờ hiệu lực (tối đa một) — web sửa / huỷ.</summary>
public sealed record PendingVersionDto(Guid Id, int Number, DateOnly EffectiveDate, string Reason);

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
    IReadOnlyList<CheckInMetricDto> CheckInMetrics,
    DateOnly? EndedOn = null, // @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-011
    PhaseVersionMetaDto? CurrentVersion = null, // @BR-f06b-phien-ban-giao-an-023: bản đang áp dụng (bảng nội dung = bản này — ADR-002)
    PendingVersionDto? PendingVersion = null, // @BR-f06b-phien-ban-giao-an-012
    DateOnly? PausedSince = null, // @BR-f10-chuyen-phase-015: ngày tạm dừng (null = không tạm dừng)
    IReadOnlyList<PausePeriodDto>? Pauses = null, // @ADR-f10-chuyen-phase-002: các khoảng tạm dừng theo ngày dừng
    string? Conclusion = null, // @ADR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-002: DTO admin (học viên đọc MyPhaseConclusionDto)
    string? NextPhaseNote = null, // @BR-f10-chuyen-phase-005: chỉ coach
    DateTimeOffset? ConclusionUpdatedAt = null) // @BR-f10-chuyen-phase-006
{
    /// <param name="clock">@BR-f10-chuyen-phase-006: ConclusionUpdatedAt trả theo giờ Việt Nam, cùng PUT …/conclusion và /summary.</param>
    public static PhaseDetailDto From(Phase p, IClock clock) => new(
        p.Id, p.StudentId, p.Name, p.StartDate, p.EndDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, p.Status.ToString(),
        p.Timeline.WeekRanges().Select(w => new WeekRangeDto(w.Number, w.Start, w.End, w.PausedDays)).ToList(), // @BR-f05a-phase-buoi-tap-006 @BR-f10-chuyen-phase-021
        p.Sessions.OrderBy(s => s.Position).Select(PhaseSessionDto.From).ToList(), // @ADR-f05a-phase-buoi-tap-002
        StudentVersion.Format(p.Version), // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
        MenuMapping.ToMenu(p), // @ADR-f05b-thuc-don-chi-tieu-002
        MenuMapping.ToOriginalMenu(p),
        p.Supplements.Select(SupplementDto.From).ToList(),
        TargetsDto.Of(p.Targets), // @ADR-f05b-thuc-don-chi-tieu-009
        CheckInMetricDto.ListFrom(p.CheckInMetrics), // @ADR-f05b-thuc-don-chi-tieu-010
        p.EndedOn,
        p.CurrentVersion is { } current ? new PhaseVersionMetaDto(current.Number, current.EffectiveDate) : null,
        p.PendingVersion is { } pending ? new PendingVersionDto(pending.Id, pending.Number, pending.EffectiveDate, pending.Reason) : null,
        p.PausedSince,
        p.Pauses.Select(x => new PausePeriodDto(x.PausedOn, x.ResumedOn)).ToList(),
        p.Conclusion,
        p.NextPhaseNote,
        p.ConclusionUpdatedAt is { } at ? clock.ToVietnamTime(at) : null);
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

/// <summary>@ADR-f06a-phat-hanh-vong-doi-002: một lỗi chặn trong extension "issues" của phase.not_publishable.</summary>
public sealed record PublishIssueDto(string Code, string Text, IReadOnlyList<string> Sessions);

/// <summary>@ADR-f06a-phat-hanh-vong-doi-011: mức của một dòng "Kiểm tra trước khi phát hành".</summary>
public static class PublishCheckLevels
{
    public const string Ok = "ok";
    public const string Warn = "warn";
    public const string Block = "block";
}

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: mã dòng kiểm tra ngoài 3 mã của PublishBlocker. block: publish_not_draft (BR-001), student_ended
/// (BR-002), overlaps (BR-007), running_exists (BR-013, OQ-05); warn/ok do Task 2 dùng (BR-008…011).
/// </summary>
public static class PublishCheckCodes
{
    public const string PublishNotDraft = "publish_not_draft";
    public const string StudentEnded = "student_ended";
    public const string Overlaps = "overlaps";
    public const string RunningExists = "running_exists";
    public const string ExerciseWithoutVideo = "exercise_without_video";
    public const string SessionsMismatch = "sessions_mismatch";
    public const string MenuEmpty = "menu_empty";
    public const string CheckInNone = "checkin_none";
    public const string ScheduleOk = "schedule_ok";
    public const string MenuOk = "menu_ok";
    public const string CheckInOk = "checkin_ok";
}

/// <summary>Một dòng kiểm tra: <see cref="ExerciseId"/> chỉ có ở exercise_without_video (web dựng link "Thêm video").</summary>
public sealed record PublishCheckItemDto(string Level, string Code, string Text, IReadOnlyList<string> Sessions, Guid? ExerciseId);

/// <summary>Buổi học viên thấy ngày đầu tiên; <see cref="DurationMinutes"/> null = chưa đặt thời lượng.</summary>
public sealed record PublishPreviewSessionDto(string Name, int ExerciseCount, int? DurationMinutes);

/// <summary><see cref="Date"/> = max(ngày bắt đầu, hôm nay); <see cref="Session"/> null = ngày nghỉ.</summary>
public sealed record PublishPreviewDto(DateOnly Date, PublishPreviewSessionDto? Session, string? Goal);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-002: kết quả GET …/publish-check. <see cref="Today"/> = IClock.Today (giờ VN) để
/// web chọn lựa chọn "Khi nào phát hành"; <see cref="CanPublish"/> = không có dòng block. <see cref="PreviewToday"/> chỉ có khi ngày bắt đầu
/// sau hôm nay: xem trước nếu coach chọn "Phát hành ngay" (bắt đầu hôm nay — PO chốt 2026-12-05).
/// </summary>
public sealed record PublishCheckDto(
    Guid PhaseId,
    string PhaseName,
    string Status,
    string Version,
    DateOnly Today,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    int SessionsPerWeek,
    bool ProgramHasRunning,
    string? RunningPhaseName,
    bool CanPublish,
    IReadOnlyList<PublishCheckItemDto> Items,
    PublishPreviewDto Preview,
    PublishPreviewDto? PreviewToday);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: một dòng lịch sử phase (cũ → mới). <see cref="OccurredAt"/> theo giờ VN
/// (+07:00); <see cref="ActorName"/> = tên hiển thị coach, hoặc "Hệ thống" khi <see cref="BySystem"/>. Không có email.
/// @BR-f06a-phat-hanh-vong-doi-023: <see cref="Reason"/> = lý do kết thúc (phase.ended), lý do phiên bản hoặc lý do F10.
/// @BR-f06b-phien-ban-giao-an-020: <see cref="VersionNumber"/> / <see cref="EffectiveDate"/> chỉ ở dòng phase.version_*.
/// @ADR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030: số tuần gia hạn, ngày kết thúc dự kiến trước / sau, số ngày dừng,
/// ngày bắt đầu cũ / mới (phase.paused / resumed / extended / shifted).
/// </summary>
public sealed record PhaseHistoryItemDto(
    DateTimeOffset OccurredAt,
    string Action,
    string? From,
    string? To,
    DateOnly? StartDate,
    DateOnly? EndedOn,
    bool BySystem,
    string ActorName,
    string? Reason = null,
    int? VersionNumber = null,
    DateOnly? EffectiveDate = null,
    string? Label = null,
    int? WeeksAdded = null,
    DateOnly? PreviousEnd = null,
    DateOnly? NewEnd = null,
    int? PausedDays = null,
    DateOnly? PreviousStart = null,
    DateOnly? NewStart = null);
