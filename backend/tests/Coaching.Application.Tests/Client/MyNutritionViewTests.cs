using Coaching.Application.Client;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Client;

public sealed class MyNutritionViewTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly FoodSnapshot Chicken = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(165m, 0m, 3.6m, 23m));
    private static readonly FoodSnapshot Coffee = new("Cà phê đen", FoodGroup.Other, FoodUnit.Gram, null);

    // @BR-f11-hom-nay-lich-dinh-duong-022: mục tiêu = tổng các món tính được macro; món không tính macro vẫn hiện, CountsMacro = false, góp 0
    [Fact]
    public void BR022_Totals_sum_only_items_with_macros()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 30), [("Bữa sáng", new TimeOnly(7, 0), [(Chicken, 200m), (Coffee, 200m)])], []);

        var dto = MyNutritionViews.From(phase, D(12, 1));

        Assert.Equal(new MyMacroDto(330m, 0m, 7.2m, 46m), dto.Totals);
        var items = Assert.Single(dto.Meals).Items;
        Assert.Equal(new MyMealItemDto("Cà phê đen", 200m, "Gram", false), items[1]);
        Assert.True(items[0].CountsMacro);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-022: phase chưa có thực đơn → không có mục tiêu (Totals null), không có bữa
    [Fact]
    public void BR022_No_menu_means_no_totals()
    {
        var dto = MyNutritionViews.From(ClientPhaseFixtures.Running(D(11, 30), [], []), D(12, 1));

        Assert.Null(dto.Totals);
        Assert.Empty(dto.Meals);
        Assert.NotNull(dto.Phase);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-023: Pre/Post-workout → ngày tập; Vitamin/Vi chất → mỗi ngày; giữ thứ tự coach soạn
    [Fact]
    public void BR023_Supplement_schedule_follows_the_group()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 30), [],
        [
            new SupplementDraft("Creatine", "5 g", "PostWorkout", "Sau tập"),
            new SupplementDraft("Vitamin D", "1 viên", "Vitamin", "Bữa sáng"),
            new SupplementDraft("Caffeine", null, "PreWorkout", null),
            new SupplementDraft("Kẽm", null, "Micronutrient", null),
        ]);

        var dto = MyNutritionViews.From(phase, D(12, 1));

        Assert.Equal(
            [("Creatine", "PostWorkout", "TrainingDays"), ("Vitamin D", "Vitamin", "EveryDay"), ("Caffeine", "PreWorkout", "TrainingDays"),
             ("Kẽm", "Micronutrient", "EveryDay")],
            dto.Supplements.Select(s => (s.Name, s.Group, s.Schedule)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-022: thực đơn theo phiên bản hiệu lực từng ngày; "áp dụng từ" = ngày hiệu lực
    [Fact]
    public void BR022_Menu_follows_the_version_effective_today()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 30), [("Bữa sáng", null, [(Chicken, 100m)])], []);
        ClientPhaseFixtures.AddVersion(phase, D(12, 3), content => content with
        {
            Meals = [new MealContent(Guid.NewGuid(), "Bữa sáng", null, null, null, [new MealItemContent(Guid.NewGuid(), Guid.NewGuid(), Chicken, 200m, null)])],
        });

        var before = MyNutritionViews.From(phase, D(12, 2));
        var after = MyNutritionViews.From(phase, D(12, 3));

        Assert.Equal((165m, (DateOnly?)D(11, 30)), (before.Totals!.Kcal, before.EffectiveFrom));
        Assert.Equal((330m, (DateOnly?)D(12, 3)), (after.Totals!.Kcal, after.EffectiveFrom));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: phase Đã kết thúc → thực đơn của ngày kết thúc thực tế
    [Fact]
    public void BR022_Ended_phase_uses_the_menu_on_its_end_date()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 2), [("Bữa trưa", null, [(Chicken, 100m)])], []);
        // bản chờ hiệu lực 25/11 (sau ngày kết thúc 20/11) đổi thực đơn thành 200 g ức gà — phase kết thúc trước ngày đó nên bản này không bao giờ áp dụng
        var later = phase.LatestContent() with
        {
            Meals = phase.LatestContent().Meals.Select(m => m with { Items = m.Items.Select(i => i with { Quantity = 200m }).ToList() }).ToList(),
        };
        phase.CreateVersion(later, D(11, 25), "Tăng đạm", D(11, 15), Guid.NewGuid(),
            new DateTimeOffset(D(11, 15).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)));
        phase.End(D(11, 20), "Đạt mục tiêu");

        var dto = MyNutritionViews.From(phase, D(12, 14));

        Assert.Equal(("Ended", 165m), (dto.Phase!.Status, dto.Totals!.Kcal));
        Assert.Equal(100m, Assert.Single(Assert.Single(dto.Meals).Items).Quantity);
        Assert.True(dto.EffectiveFrom < D(11, 25));
    }
}
