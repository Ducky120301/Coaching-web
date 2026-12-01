using Coaching.Domain.Foods;

namespace Coaching.Domain.Tests.Foods;

public sealed class FoodVisibilityTests
{
    private static Food Create() => Food.Create(Guid.NewGuid(), "Táo", FoodGroup.Fruit, FoodUnit.Gram);

    // @BR-f04-thu-vien-thuc-pham-008: ẩn → đang ẩn; ẩn lại không lỗi; bỏ ẩn → hết ẩn; tên/nhóm/số liệu không đổi
    [Fact]
    public void BR008_Hide_and_unhide_toggle_only_visibility()
    {
        var food = Create();
        food.SetNutrition(FoodNutrition.Create(52m, 13.8m, 0.2m, 0.3m));

        food.Hide();
        food.Hide();
        Assert.True(food.IsHidden);

        food.Unhide();
        food.Unhide();
        Assert.False(food.IsHidden);
        Assert.Equal(("Táo", FoodGroup.Fruit, 52m), (food.Name, food.Group, food.Nutrition!.Kcal));
    }
}
