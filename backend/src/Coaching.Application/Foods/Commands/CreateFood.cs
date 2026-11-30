using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

public sealed class CreateFoodHandler(
    CurrentCoach currentCoach,
    IFoodRepository foods,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FoodDetailDto>> HandleAsync(SaveFoodCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        var classified = FoodClassification.Resolve(command.Group, command.Unit); // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
        if (!classified.IsSuccess)
            return classified.Error!;
        var (group, unit) = classified.Value;

        // @BR-f04-thu-vien-thuc-pham-001 → 400 food.name_required / food.name_too_long
        var food = Food.Create(coach.Id, command.Name, group, unit);
        // @BR-f04-thu-vien-thuc-pham-005…007, 012 @ADR-f04-thu-vien-thuc-pham-004 → 400 food.nutrition_*
        food.SetNutrition(FoodNutrition.Create(command.Kcal, command.Carb, command.Fat, command.Protein));

        // @BR-f04-thu-vien-thuc-pham-002: trùng tên chuẩn hoá (kể cả đang ẩn, bất kể đơn vị) → 409; trùng thực phẩm đang ẩn → gợi ý bỏ ẩn
        if (await foods.FindByKeyAsync(coach.Id, food.NameKey, ct) is { } existing)
            return FoodErrors.Duplicate(existing.IsHidden ? existing.Id : null);

        foods.Add(food);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException)
        {
            return FoodErrors.Duplicate(null); // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: hai request đua nhau
        }

        return FoodDetailDto.From(food);
    }
}
