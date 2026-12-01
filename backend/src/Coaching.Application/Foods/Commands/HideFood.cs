using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

/// <summary>@BR-f04-thu-vien-thuc-pham-008: ẩn thực phẩm (không cần version — chỉ đổi cờ ẩn).</summary>
public sealed class HideFoodHandler(CurrentCoach currentCoach, IFoodRepository foods, IUnitOfWork unitOfWork)
{
    public Task<Result<FoodDetailDto>> HandleAsync(Guid id, CancellationToken ct = default) =>
        FoodVisibility.ChangeAsync(currentCoach, foods, unitOfWork, id, f => f.Hide(), ct);
}

/// <summary>@BR-f04-thu-vien-thuc-pham-008: bỏ ẩn thực phẩm.</summary>
public sealed class UnhideFoodHandler(CurrentCoach currentCoach, IFoodRepository foods, IUnitOfWork unitOfWork)
{
    public Task<Result<FoodDetailDto>> HandleAsync(Guid id, CancellationToken ct = default) =>
        FoodVisibility.ChangeAsync(currentCoach, foods, unitOfWork, id, f => f.Unhide(), ct);
}

internal static class FoodVisibility
{
    public static async Task<Result<FoodDetailDto>> ChangeAsync(CurrentCoach currentCoach, IFoodRepository foods,
        IUnitOfWork unitOfWork, Guid id, Action<Food> change, CancellationToken ct)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác → 404
        if (await foods.GetAsync(id, coach.Id, ct) is not { } food)
            return FoodErrors.NotFound;

        change(food);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return FoodErrors.VersionConflict; // thực phẩm bị sửa ở nơi khác giữa lúc đọc và lúc lưu
        }

        return FoodDetailDto.From(food);
    }
}
