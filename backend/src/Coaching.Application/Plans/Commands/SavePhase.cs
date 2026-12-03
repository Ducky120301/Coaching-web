using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003 @ADR-f05b-thuc-don-chi-tieu-002: "Lưu nháp" gửi trọn phase + version lúc mở. null ở thông tin = coach
/// chưa nhập (Domain báo lỗi theo mã); <see cref="Sessions"/> / <see cref="Meals"/> null = giữ nguyên phần đó (thân F05a vẫn hợp lệ —
/// NFR-f05b-thuc-don-chi-tieu-003).
/// </summary>
public sealed record SavePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    IReadOnlyList<SessionDraft>? Sessions,
    string? Version,
    IReadOnlyList<MealCommand?>? Meals = null,
    // @ADR-f05b-thuc-don-chi-tieu-006: true = chốt thực đơn (sau khi thay) làm thực đơn gốc; null/false = không chốt
    bool? PinOriginalMenu = null,
    // @ADR-f05b-thuc-don-chi-tieu-002: null = giữ nguyên; có = thay trọn danh sách
    IReadOnlyList<SupplementCommand?>? Supplements = null,
    // @ADR-f05b-thuc-don-chi-tieu-009 @ADR-f05b-thuc-don-chi-tieu-010: null = giữ nguyên; có = thay trọn
    TargetsCommand? Targets = null,
    IReadOnlyList<string?>? CheckInMetrics = null)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

/// <summary>Bữa trong thân PUT. Giờ "HH:mm" hoặc null; <see cref="Id"/> null = bữa mới.</summary>
public sealed record MealCommand(
    Guid? Id,
    Guid? OriginalMealId,
    string? Name,
    string? StartTime,
    string? EndTime,
    IReadOnlyList<MealItemCommand?>? Items);

/// <summary>Món trong thân PUT. <see cref="Id"/> null = món mới (server chụp bản thư viện — Task 2).</summary>
public sealed record MealItemCommand(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity);

/// <summary>@ADR-f05b-thuc-don-chi-tieu-011: một thực phẩm bổ sung gửi lên — không Id; <see cref="Group"/> = "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient".</summary>
public sealed record SupplementCommand(string? Name, string? Dose, string? Group, string? Timing);

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu dạng cấu trúc — Kind "Exact" | "Range" | "AtLeast"; cả ba null = không đặt
/// (@BR-f05b-thuc-don-chi-tieu-035).
/// </summary>
public sealed record TargetCommand(string? Kind, decimal? From, decimal? To);

/// <summary>@ADR-f05b-thuc-don-chi-tieu-002: chỉ tiêu của phase, gửi thì thay trọn; chỉ tiêu con null = chưa đặt.</summary>
public sealed record TargetsCommand(TargetCommand? Steps, TargetCommand? Sleep, TargetCommand? Water, TargetCommand? Salt, string? Weight)
{
    // @BR-f05b-thuc-don-chi-tieu-035 … @BR-f05b-thuc-don-chi-tieu-042: Domain kiểm từng luật, lỗi DomainException mang field
    internal ActivityTargets ToTargets() => ActivityTargets.Create(
        Target(TargetType.Steps, Steps), Target(TargetType.Sleep, Sleep), Target(TargetType.Water, Water),
        Target(TargetType.Salt, Salt), Weight);

    private static ActivityTarget? Target(TargetType type, TargetCommand? command) =>
        command is null ? null : ActivityTarget.Create(type, command.Kind, command.From, command.To);
}

public sealed class SavePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IFoodRepository foods,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, SavePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05a-phase-buoi-tap-029 @BR-f05b-thuc-don-chi-tieu-047: bắt buộc version lúc mở — GetForUpdateAsync luôn ghi dòng Phases
        // nên bản cũ bị từ chối cả khi chỉ thực đơn, gốc, bổ sung, chỉ tiêu hay check-in đổi
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coach.Id, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007 @BR-f05b-thuc-don-chi-tieu-048: học viên đã kết thúc coaching → không
        // sửa phase nào (kiểm TRƯỚC mọi phần mới); Tạm dừng vẫn soạn được
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f05b-thuc-don-chi-tieu-002: Meals null → giữ nguyên thực đơn; thân hỏng → 400 trước khi đổi gì
        IReadOnlyList<MealDraft>? menu = null;
        if (command.Meals is not null && (menu = MenuMapping.ToDrafts(command.Meals)) is null)
            return PhaseErrors.MenuInvalid;

        // phần tử null trong supplements (thân JSON lỗi) → 400 thay vì NullReferenceException
        if (command.Supplements?.Any(s => s is null) ?? false)
            return PhaseErrors.MenuInvalid;

        // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-003…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011:
        // thay toàn bộ thông tin → 400 phase.* (phase giữ nguyên)
        phase.UpdateInfo(command.ToInfo());

        // @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-018 @BR-f05a-phase-buoi-tap-019 @ADR-f05a-phase-buoi-tap-002:
        // Sessions null → giữ nguyên buổi; có → thay trọn danh sách buổi (DomainException → 400 trước khi lưu)
        if (command.Sessions is not null)
        {
            // phần tử null (thân JSON lỗi) → 400 thay vì NullReferenceException
            if (command.Sessions.Any(s => s is null || (s.Exercises?.Any(e => e is null) ?? false)))
                return PhaseErrors.SessionsInvalid;

            // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
            // server chụp bản + áp liều mặc định, không tin client; một truy vấn bài + một truy vấn danh mục (NFR-f05a-phase-buoi-tap-001)
            var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coach.Id,
                PlanExerciseLibrary.ExerciseIdsOf(command.Sessions), ct);
            phase.ReplaceSessions(command.Sessions, library.SnapshotFor, library.DefaultDoseFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-001 … 012 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-003: thay trọn thực đơn;
        // server chụp bản thực phẩm, không tin client; một truy vấn thực phẩm (NFR-f05b-thuc-don-chi-tieu-001)
        if (menu is not null)
        {
            var foodLibrary = await PlanFoodLibrary.LoadAsync(foods, coach.Id, PlanFoodLibrary.FoodIdsOf(menu), ct);
            phase.ReplaceMenu(menu, foodLibrary.SnapshotFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt sau khi thay thực đơn — bản gốc là thực đơn của lần lưu này
        if (command.PinOriginalMenu == true)
            phase.PinOriginalMenu();

        // @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách (DomainException supplement.* → 400)
        if (command.Supplements is { } supplements)
            phase.ReplaceSupplements(supplements
                .Select(s => new SupplementDraft(s!.Name, s.Dose, s.Group, s.Timing))
                .ToList());

        // @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036
        // @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
        // @BR-f05b-thuc-don-chi-tieu-041 @BR-f05b-thuc-don-chi-tieu-042: targets null = giữ nguyên; có = thay trọn (400 target.* kèm field)
        if (command.Targets is { } targets)
            phase.SetTargets(targets.ToTargets());

        // @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: checkInMetrics null = giữ nguyên; [] = không chỉ số nào;
        // mã lạ/null → 400 checkin.metric_invalid
        if (command.CheckInMetrics is { } metrics)
            phase.SetCheckInMetrics(CheckInMetrics.Parse(metrics));

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // @BR-f05a-phase-buoi-tap-029
        }
        catch (ReferenceConstraintException e) when (e.ConstraintName?.EndsWith("_Foods_FoodId", StringComparison.Ordinal) == true)
        {
            return PhaseErrors.FoodUnavailable; // @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm bị xoá giữa lúc kiểm và lúc ghi
        }
        catch (ReferenceConstraintException)
        {
            return PhaseErrors.ExerciseUnavailable; // bài bị xoá khỏi thư viện giữa lúc kiểm và lúc ghi (FK SQL 547)
        }

        return PhaseDetailDto.From(phase);
    }
}
