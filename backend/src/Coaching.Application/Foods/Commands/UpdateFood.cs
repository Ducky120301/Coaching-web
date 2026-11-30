using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

public sealed class UpdateFoodHandler(
    CurrentCoach currentCoach,
    IFoodRepository foods,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FoodDetailDto>> HandleAsync(Guid id, SaveFoodCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return FoodErrors.VersionRequired; // @BR-f04-thu-vien-thuc-pham-014

        // NFR-f04-thu-vien-thuc-pham-002: thực phẩm không tồn tại hoặc của coach khác → 404
        if (await foods.GetForUpdateAsync(id, coach.Id, version, ct) is not { } food)
            return FoodErrors.NotFound;

        var classified = FoodClassification.Resolve(command.Group, command.Unit);
        if (!classified.IsSuccess)
            return classified.Error!;
        var (group, unit) = classified.Value;

        food.Rename(command.Name); // @BR-f04-thu-vien-thuc-pham-001
        food.Classify(group, unit); // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
        // @BR-f04-thu-vien-thuc-pham-005…007, 012 @ADR-f04-thu-vien-thuc-pham-004: thay toàn bộ; cả 4 null → không tính macro
        food.SetNutrition(FoodNutrition.Create(command.Kcal, command.Carb, command.Fat, command.Protein));

        // @BR-f04-thu-vien-thuc-pham-002: đổi thành tên của thực phẩm KHÁC → 409 (giữ tên cũ); trùng chính nó (đổi hoa/thường) → lưu được
        if (await foods.FindByKeyAsync(coach.Id, food.NameKey, ct) is { } other && other.Id != food.Id)
            return FoodErrors.Duplicate(other.IsHidden ? other.Id : null);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return FoodErrors.VersionConflict; // @BR-f04-thu-vien-thuc-pham-014
        }
        catch (UniqueConstraintException)
        {
            return FoodErrors.Duplicate(null); // @BR-f04-thu-vien-thuc-pham-002: hai request đua nhau
        }

        // @BR-f04-thu-vien-thuc-pham-013: chỉ bản trong thư viện đổi; thực đơn (F05) giữ bản chụp số liệu
        return FoodDetailDto.From(food);
    }
}
