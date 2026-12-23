using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportSuggestionsNutritionTests
{
    // @BR-f15-import-giao-an-claude-018
    [Theory]
    [InlineData("150 gram", FoodUnit.Gram, "150")]
    [InlineData("3 quả", FoodUnit.Piece, "3")]
    [InlineData("1 spoon", FoodUnit.Spoon, "1")]
    [InlineData("1 muỗng", FoodUnit.Scoop, "1")]
    [InlineData("1,5 thìa", FoodUnit.Teaspoon, "1.5")]
    public void BR018_Quantity_in_the_library_unit_is_taken_as_is(string text, FoodUnit unit, string value) =>
        Assert.Equal(ImportReading.Ok(value), ImportSuggestions.Quantity(text, unit));

    // @BR-f15-import-giao-an-claude-019: khoảng → trung điểm; gram làm tròn nguyên (nửa lên), đơn vị khác bội 0,5
    [Theory]
    [InlineData("80-90 gram", FoodUnit.Gram, "85")]
    [InlineData("1.5 gram", FoodUnit.Gram, "2")]
    [InlineData("2-3 thìa", FoodUnit.Teaspoon, "2.5")]
    [InlineData("0.2 quả", FoodUnit.Piece, "0.5")]
    public void BR019_Range_or_invalid_amount_suggests_a_valid_amount(string text, FoodUnit unit, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Quantity(text, unit));

    // @BR-f15-import-giao-an-claude-019: khác đơn vị thư viện → không gợi ý số, coach nhập
    [Theory]
    [InlineData("1 spoon", FoodUnit.Gram)]
    [InlineData("1 serving", FoodUnit.Gram)]
    [InlineData("150", FoodUnit.Gram)]
    public void BR019_Other_unit_has_no_suggestion(string text, FoodUnit unit) =>
        Assert.Equal(ImportReading.Suggest(null), ImportSuggestions.Quantity(text, unit));

    // @BR-f15-import-giao-an-claude-019
    [Fact]
    public void BR019_Confirmed_amount_is_checked_against_the_unit()
    {
        Assert.Equal(85m, ImportSuggestions.TryQuantity("85", FoodUnit.Gram));
        Assert.Null(ImportSuggestions.TryQuantity("1.5", FoodUnit.Gram));
        Assert.Equal(2.5m, ImportSuggestions.TryQuantity("2,5", FoodUnit.Teaspoon));
        Assert.Null(ImportSuggestions.TryQuantity(null, FoodUnit.Gram));
    }

    // @BR-f15-import-giao-an-claude-022
    [Theory]
    [InlineData("10,000–12,000", TargetType.Steps, "10000-12000")]
    [InlineData("3 lít", TargetType.Water, "3")]
    [InlineData("3.5 lít", TargetType.Water, "3.5")]
    [InlineData("5 gram", TargetType.Salt, "5")]
    [InlineData(null, TargetType.Steps, null)]
    public void BR022_Clear_target_is_taken(string? text, TargetType type, string? value) =>
        Assert.Equal(ImportReading.Ok(value), ImportSuggestions.Target(text, type));

    // @BR-f15-import-giao-an-claude-022: khoảng → chỉ tiêu trong khoảng, một số → đúng mức
    [Fact]
    public void BR022_Target_values_become_range_or_exact()
    {
        Assert.Equal(new TargetCommand("Range", 10000m, 12000m), ImportSuggestions.ToTargetCommand("10000-12000"));
        Assert.Equal(new TargetCommand("Exact", 3.5m, null), ImportSuggestions.ToTargetCommand("3.5"));
        Assert.Null(ImportSuggestions.ToTargetCommand(null));
    }

    // @BR-f15-import-giao-an-claude-023
    [Theory]
    [InlineData("12,000–15,000 · tuần 7–8: 13,500–16,500", TargetType.Steps, "12000-15000")]
    [InlineData("uống đủ", TargetType.Water, null)]
    [InlineData("10.5 bước", TargetType.Steps, null)]
    public void BR023_Unclear_target_is_suggested(string text, TargetType type, string? suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Target(text, type));

    // @BR-f15-import-giao-an-claude-023
    [Fact]
    public void BR023_Confirmed_target_is_checked()
    {
        Assert.True(ImportSuggestions.IsValidTarget(TargetType.Steps, "12000-15000"));
        Assert.True(ImportSuggestions.IsValidTarget(TargetType.Water, null));
        Assert.False(ImportSuggestions.IsValidTarget(TargetType.Steps, "15000-12000"));
        Assert.False(ImportSuggestions.IsValidTarget(TargetType.Water, "ba lít"));
    }

    // @BR-f15-import-giao-an-claude-025
    [Theory]
    [InlineData("Pre-workout", SupplementGroup.PreWorkout)]
    [InlineData("Post-workout", SupplementGroup.PostWorkout)]
    [InlineData("Vitamin hằng ngày", SupplementGroup.Vitamin)]
    [InlineData("Vi chất khác", SupplementGroup.Micronutrient)]
    public void BR025_Group_title_maps_to_a_supplement_group(string title, SupplementGroup group) =>
        Assert.Equal(group, ImportSuggestions.SupplementGroupOf(title));

    // @BR-f15-import-giao-an-claude-026
    [Theory]
    [InlineData("Intra-workout")]
    [InlineData("")]
    [InlineData(null)]
    public void BR026_Unknown_group_title_has_no_group(string? title) => Assert.Null(ImportSuggestions.SupplementGroupOf(title));

    // @BR-f15-import-giao-an-claude-028
    [Theory]
    [InlineData("07:00", "07:00")]
    [InlineData("7:00", "07:00")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void BR028_Meal_time_is_read_or_left_empty(string? text, string? time) => Assert.Equal(time, ImportSuggestions.MealTime(text));
}
