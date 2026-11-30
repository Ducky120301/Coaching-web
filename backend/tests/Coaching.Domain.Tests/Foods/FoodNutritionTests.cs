using System.Globalization;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Tests.Foods;

public sealed class FoodNutritionTests
{
    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    /// <summary>InlineData không chứa được decimal — truyền chuỗi bất biến văn hoá ("2.6").</summary>
    private static decimal? D(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);

    // @BR-f04-thu-vien-thuc-pham-007 @ADR-f04-thu-vien-thuc-pham-004: không có số liệu nào → thực phẩm không tính macro (null)
    [Fact]
    public void BR007_No_values_means_no_macros() => Assert.Null(FoodNutrition.Create(null, null, null, null));

    // @BR-f04-thu-vien-thuc-pham-007: cả bốn bằng 0 là CÓ số liệu — khác với không tính macro
    [Fact]
    public void BR007_All_zero_is_nutrition_not_absence() =>
        Assert.Equal(new FoodNutrition(0, 0, 0, 0), FoodNutrition.Create(0, 0, 0, 0));

    // @BR-f04-thu-vien-thuc-pham-007: thiếu bất kỳ số nào trong bốn → không lưu
    [Theory]
    [InlineData(null, "0", "2.6", "22.5")]
    [InlineData("120", null, "2.6", "22.5")]
    [InlineData("120", "0", null, "22.5")]
    [InlineData("120", "0", "2.6", null)]
    public void BR007_Partial_values_are_rejected(string? kcal, string? carb, string? fat, string? protein) =>
        Assert.Equal("food.nutrition_incomplete", ErrorOf(() => FoodNutrition.Create(D(kcal), D(carb), D(fat), D(protein))));

    // @BR-f04-thu-vien-thuc-pham-006: số không âm, giữ đúng số nhập (21,13), không giới hạn tối đa theo nghiệp vụ
    [Fact]
    public void BR006_Non_negative_values_are_kept_exactly()
    {
        Assert.Equal(new FoodNutrition(654m, 0m, 65.2m, 21.13m), FoodNutrition.Create(654m, 0m, 65.2m, 21.13m));
        Assert.Equal(1_000_000m, FoodNutrition.Create(1_000_000m, 0m, 0m, 0m)!.Kcal);
        Assert.Equal(2.6m, FoodNutrition.Create(120m, 0m, 2.600m, 22.5m)!.Fat); // 2.600 = 2,6: vẫn ≤ 2 chữ số thập phân
    }

    // @BR-f04-thu-vien-thuc-pham-006: bất kỳ số nào âm → không lưu
    [Theory]
    [InlineData("-1", "0", "0", "0")]
    [InlineData("588", "-0.01", "50.4", "25.1")]
    [InlineData("588", "19.6", "-1", "25.1")]
    [InlineData("588", "19.6", "50.4", "-25.1")]
    public void BR006_Negative_values_are_rejected(string kcal, string carb, string fat, string protein) =>
        Assert.Equal("food.nutrition_negative", ErrorOf(() => FoodNutrition.Create(D(kcal), D(carb), D(fat), D(protein))));

    // @BR-f04-thu-vien-thuc-pham-006: quá 2 chữ số thập phân → không lưu
    [Fact]
    public void BR006_More_than_two_decimals_is_rejected()
    {
        Assert.Equal("food.nutrition_precision", ErrorOf(() => FoodNutrition.Create(120m, 0m, 2.6m, 23.456m)));
        Assert.Equal("food.nutrition_precision", ErrorOf(() => FoodNutrition.Create(120.001m, 0m, 2.6m, 22.5m)));
    }

    // @ADR-f04-thu-vien-thuc-pham-004: chặn kỹ thuật theo sức chứa decimal(9,2) — tránh lỗi 500 khi ghi DB
    [Fact]
    public void ADR004_Values_beyond_column_capacity_are_rejected()
    {
        Assert.Equal(FoodNutrition.MaxValue, FoodNutrition.Create(FoodNutrition.MaxValue, 0m, 0m, 0m)!.Kcal);
        Assert.Equal("food.nutrition_too_large", ErrorOf(() => FoodNutrition.Create(10_000_000m, 0m, 0m, 0m)));
    }

    // @BR-f04-thu-vien-thuc-pham-012: kcal là đúng số coach nhập — không tính lại theo 4C + 9F + 4P
    [Fact]
    public void BR012_Kcal_is_kept_as_entered()
    {
        Assert.Equal(121m, FoodNutrition.Create(121m, 0m, 13.5m, 0m)!.Kcal); // công thức ra 121,5
        Assert.Equal(120m, FoodNutrition.Create(120m, 0m, 2.6m, 22.5m)!.Kcal); // công thức ra 113,4
    }

    // @BR-f04-thu-vien-thuc-pham-005 @ADR-f04-thu-vien-thuc-pham-004: số liệu của thực phẩm là số trên cơ sở của đơn vị
    // (100g / 1 đơn vị) — aggregate giữ nguyên số, không quy đổi khi đổi đơn vị; null = không tính macro
    [Fact]
    public void BR005_Food_keeps_nutrition_per_its_unit_basis_and_can_clear_it()
    {
        var food = Food.Create(Guid.NewGuid(), "Trứng gà (quả lớn ~50g)", FoodGroup.Protein, FoodUnit.Piece);

        food.SetNutrition(FoodNutrition.Create(72m, 0.4m, 4.8m, 6.3m));
        Assert.Equal(new FoodNutrition(72m, 0.4m, 4.8m, 6.3m), food.Nutrition);

        food.Classify(FoodGroup.Protein, FoodUnit.Gram);
        Assert.Equal(new FoodNutrition(72m, 0.4m, 4.8m, 6.3m), food.Nutrition);

        food.SetNutrition(null);
        Assert.Null(food.Nutrition);
    }
}
