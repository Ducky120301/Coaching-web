using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-005: áp thân "Lưu phase" (<see cref="SavePhaseCommand"/>) lên một phase — kiểm thân, thông tin, buổi + bài
/// (chụp bản thư viện), thực đơn (chụp bản thực phẩm), chốt gốc, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in. Không lưu, không khoá,
/// không kiểm trạng thái phase / học viên. Lưu phase (F05/F06a) áp lên phase thật; phiên bản (F06b) áp lên bản làm việc tạm
/// (Phase.CreateWorkingCopy) để mọi quy tắc nội dung F05 tự áp cho phiên bản. Thân hỏng → Result lỗi (400); lỗi nội dung → DomainException (400).
/// </summary>
public sealed class PhaseContentWriter(IExerciseRepository exercises, IExerciseCategoryRepository categories, IFoodRepository foods)
{
    public async Task<Result> ApplyAsync(Phase target, SavePhaseCommand command, Guid coachId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(command);

        // @ADR-f05b-thuc-don-chi-tieu-002: Meals null → giữ nguyên thực đơn; thân hỏng → 400 trước khi đổi gì
        IReadOnlyList<MealDraft>? menu = null;
        if (command.Meals is not null && (menu = MenuMapping.ToDrafts(command.Meals)) is null)
            return Result.Failure(PhaseErrors.MenuInvalid);

        // phần tử null trong supplements (thân JSON lỗi) → 400 thay vì NullReferenceException
        if (command.Supplements?.Any(s => s is null) ?? false)
            return Result.Failure(PhaseErrors.MenuInvalid);

        // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-003…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011:
        // thay toàn bộ thông tin → 400 phase.* (phase giữ nguyên)
        target.UpdateInfo(command.ToInfo());

        // @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-018 @BR-f05a-phase-buoi-tap-019 @ADR-f05a-phase-buoi-tap-002:
        // Sessions null → giữ nguyên buổi; có → thay trọn danh sách buổi (DomainException → 400 trước khi lưu)
        if (command.Sessions is not null)
        {
            // phần tử null (thân JSON lỗi) → 400 thay vì NullReferenceException
            if (command.Sessions.Any(s => s is null || (s.Exercises?.Any(e => e is null) ?? false)))
                return Result.Failure(PhaseErrors.SessionsInvalid);

            // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
            // server chụp bản + áp liều mặc định, không tin client; một truy vấn bài + một truy vấn danh mục (NFR-f05a-phase-buoi-tap-001)
            var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coachId,
                PlanExerciseLibrary.ExerciseIdsOf(command.Sessions), ct);
            target.ReplaceSessions(command.Sessions, library.SnapshotFor, library.DefaultDoseFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-001 … 012 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-003: thay trọn thực đơn;
        // server chụp bản thực phẩm, không tin client; một truy vấn thực phẩm (NFR-f05b-thuc-don-chi-tieu-001)
        if (menu is not null)
        {
            var foodLibrary = await PlanFoodLibrary.LoadAsync(foods, coachId, PlanFoodLibrary.FoodIdsOf(menu), ct);
            target.ReplaceMenu(menu, foodLibrary.SnapshotFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt sau khi thay thực đơn — bản gốc là thực đơn của lần lưu này
        if (command.PinOriginalMenu == true)
            target.PinOriginalMenu();

        // @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách (DomainException supplement.* → 400)
        if (command.Supplements is { } supplements)
            target.ReplaceSupplements(supplements
                .Select(s => new SupplementDraft(s!.Name, s.Dose, s.Group, s.Timing))
                .ToList());

        // @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036
        // @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
        // @BR-f05b-thuc-don-chi-tieu-041 @BR-f05b-thuc-don-chi-tieu-042: targets null = giữ nguyên; có = thay trọn (400 target.* kèm field)
        if (command.Targets is { } targets)
            target.SetTargets(targets.ToTargets());

        // @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: checkInMetrics null = giữ nguyên; [] = không chỉ số nào;
        // mã lạ/null → 400 checkin.metric_invalid
        if (command.CheckInMetrics is { } metrics)
            target.SetCheckInMetrics(CheckInMetrics.Parse(metrics));

        return Result.Success();
    }
}
