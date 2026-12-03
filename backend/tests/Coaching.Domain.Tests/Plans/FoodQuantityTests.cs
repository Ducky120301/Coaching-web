using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class FoodQuantityTests
{
    private const string GramMessage = "Lượng tính theo gram là số nguyên lớn hơn 0.";

    // @BR-f05b-thuc-don-chi-tieu-011: gram là số nguyên lớn hơn 0, không có mức tối đa (OQ-12)
    [Theory]
    [InlineData(1)]
    [InlineData(250)]
    [InlineData(6000)]
    [InlineData(99_999_999)]
    public void BR011_Whole_grams_above_zero_are_kept_without_a_maximum(int grams)
    {
        Assert.Equal(grams, FoodQuantity.Create(FoodUnit.Gram, grams).Value);
    }

    // @BR-f05b-thuc-don-chi-tieu-011
    [Theory]
    [InlineData("0")]
    [InlineData("150.5")]
    [InlineData("-1")]
    [InlineData(null)]
    [InlineData("100000000")] // vượt khả năng lưu của cột decimal(9,1) — dữ liệu không hợp lệ, không phải mức trần nghiệp vụ
    public void BR011_Other_gram_amounts_are_rejected_with_the_gram_message(string? text)
    {
        decimal? value = text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        var error = Assert.Throws<DomainException>(() => FoodQuantity.Create(FoodUnit.Gram, value));

        Assert.Equal(("menu.quantity_invalid", GramMessage), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-012: quả/scoop/muỗng/thìa là bội số của 0,5 lớn hơn 0, không có mức tối đa (OQ-12)
    [Theory]
    [InlineData(FoodUnit.Piece, "0.5")]
    [InlineData(FoodUnit.Piece, "2")]
    [InlineData(FoodUnit.Scoop, "1.5")]
    [InlineData(FoodUnit.Spoon, "60.5")]
    [InlineData(FoodUnit.Teaspoon, "0.5")]
    public void BR012_Half_steps_above_zero_are_kept_without_a_maximum(FoodUnit unit, string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(value, FoodQuantity.Create(unit, value).Value);
    }

    // @BR-f05b-thuc-don-chi-tieu-012: câu chữ theo đúng đơn vị
    [Theory]
    [InlineData(FoodUnit.Piece, "0", "quả")]
    [InlineData(FoodUnit.Piece, "1.3", "quả")]
    [InlineData(FoodUnit.Spoon, "100000000", "muỗng")] // vượt khả năng lưu của cột decimal(9,1)
    [InlineData(FoodUnit.Scoop, null, "scoop")]
    [InlineData(FoodUnit.Teaspoon, "0.25", "thìa")]
    public void BR012_Other_count_amounts_are_rejected_with_the_unit_in_the_message(FoodUnit unit, string? text, string label)
    {
        decimal? value = text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        var error = Assert.Throws<DomainException>(() => FoodQuantity.Create(unit, value));

        Assert.Equal(("menu.quantity_invalid", $"Lượng tính theo {label} là bội số của 0,5 lớn hơn 0."), (error.Code, error.Message));
    }
}
