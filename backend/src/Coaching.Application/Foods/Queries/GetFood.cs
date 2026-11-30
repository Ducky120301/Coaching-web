using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Queries;

public sealed class GetFoodHandler(CurrentCoach currentCoach, IFoodRepository foods)
{
    public async Task<Result<FoodDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác coi như không tồn tại
        if (await foods.GetAsync(id, coach.Id, ct) is not { } food)
            return FoodErrors.NotFound;

        return FoodDetailDto.From(food);
    }
}
