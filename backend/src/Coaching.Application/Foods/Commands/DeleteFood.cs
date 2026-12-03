using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

public sealed class DeleteFoodHandler(
    CurrentCoach currentCoach,
    IFoodRepository foods,
    IFoodUsage usage,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return Result.Failure(StudentErrors.CoachNotFound);
        if (await foods.GetAsync(id, coach.Id, ct) is not { } food)
            return Result.Failure(FoodErrors.NotFound); // NFR-f04-thu-vien-thuc-pham-002

        // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm đang có trong thực đơn chỉ ẩn được
        if (await usage.IsUsedAsync(food.Id, ct))
            return Result.Failure(FoodErrors.InUse);

        // @BR-f04-thu-vien-thuc-pham-009: xoá thật → tên rời chỉ mục duy nhất, thêm lại được
        foods.Remove(food);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(FoodErrors.VersionConflict);
        }
        catch (ReferenceConstraintException)
        {
            // @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: phase vừa thêm món giữa bước kiểm và lệnh xoá →
            // FK NO ACTION của PhaseMealItems/PhaseOriginalMealItems chặn (SQL 547)
            return Result.Failure(FoodErrors.InUse);
        }
        return Result.Success();
    }
}
