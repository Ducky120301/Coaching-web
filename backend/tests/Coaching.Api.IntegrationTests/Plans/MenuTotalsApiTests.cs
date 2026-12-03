using System.Net.Http.Json;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.PhaseMenuRequests;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class MenuTotalsApiTests(ApiFactory factory)
{
    // @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014 @BR-f05b-thuc-don-chi-tieu-015 @BR-f05b-thuc-don-chi-tieu-016
    // @BR-f05b-thuc-don-chi-tieu-017 @ADR-f05b-thuc-don-chi-tieu-004: per (bản chụp), amounts của món, totals của bữa và ngày
    [Fact]
    public async Task BR013_BR017_Amounts_and_totals_follow_the_spec_examples()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà", "Protein", "Gram", 165m, 0m, 3.6m, 23m);
        var rice = await FoodAsync(admin, "Cơm trắng", "Carb", "Gram", 130m, 28.2m, 0.3m, 2.7m);
        var egg = await FoodAsync(admin, "Trứng gà", "Protein", "Piece", 72m, 0.4m, 4.8m, 6.3m);
        var whey = await FoodAsync(admin, "Whey", "Protein", "Scoop", 92m, 0m, 0m, 23m);
        var salt = await FoodAsync(admin, "Muối hồng", "Other", "Gram", null, null, null, null);

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin),
            Meal("Bữa sáng", null, null, Item(egg.Id, 2), Item(whey.Id, 1.5m)),
            Meal("Bữa trưa", null, null, Item(chicken.Id, 200), Item(rice.Id, 250), Item(salt.Id, 2)));
        var read = await PhaseRequests.GetAsync(admin, saved.Id);

        foreach (var menu in new[] { saved.Menu, read.Menu })
        {
            var breakfast = menu.Meals[0];
            Assert.Equal(new MacroDto(144m, 0.8m, 9.6m, 12.6m), breakfast.Items[0].Amounts);
            Assert.Equal(138m, breakfast.Items[1].Amounts.Kcal);
            Assert.Equal(new MacroDto(282m, 0.8m, 9.6m, 47.1m), breakfast.Totals);

            var lunch = menu.Meals[1];
            Assert.Equal(46m, lunch.Items[0].Amounts.Protein);
            Assert.Equal(325m, lunch.Items[1].Amounts.Kcal);
            Assert.Equal((null as MacroDto, MacroDto.Zero), (lunch.Items[2].Per, lunch.Items[2].Amounts));
            Assert.Equal(new MacroDto(655m, 70.5m, 7.95m, 52.75m), lunch.Totals);

            Assert.Equal(new MacroDto(937m, 71.3m, 17.55m, 99.85m), menu.Totals);
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-018: DTO trả số chưa làm tròn (0,04 × 3 = 0,12) — làm tròn là việc của web
    [Fact]
    public async Task BR018_Totals_are_returned_unrounded()
    {
        var admin = await factory.AdminClientAsync();
        var oil = await FoodAsync(admin, "Dầu", "Fat", "Gram", 0.36m, 0m, 0.04m, 0m);

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin),
            Meal("Bữa phụ", null, null, Item(oil.Id, 100), Item(oil.Id, 100), Item(oil.Id, 100)));

        Assert.All(saved.Menu.Meals[0].Items, i => Assert.Equal(0.04m, i.Amounts.Fat));
        Assert.Equal(0.12m, saved.Menu.Meals[0].Totals.Fat);
        Assert.Equal(0.12m, saved.Menu.Totals.Fat);
    }

    // @BR-f05b-thuc-don-chi-tieu-016 @ADR-f05b-thuc-don-chi-tieu-004: tổng không phải dữ liệu nhập — "totals"/"amounts" trong thân PUT bị bỏ qua
    [Fact]
    public async Task BR016_Totals_sent_by_the_client_are_ignored()
    {
        var admin = await factory.AdminClientAsync();
        var rice = await FoodAsync(admin, "Cơm trắng", "Carb", "Gram", 130m, 28.2m, 0.3m, 2.7m);
        var phase = await NewPhaseAsync(admin);

        var json = await PutAsync(admin, phase.Id, new
        {
            name = phase.Name, startDate = phase.StartDate, weeks = phase.Weeks, sessionsPerWeek = phase.SessionsPerWeek,
            version = phase.Version,
            meals = new[]
            {
                new
                {
                    name = "Bữa trưa",
                    totals = new { kcal = 9999, carb = 1, fat = 1, protein = 1 },
                    items = new[] { new { foodId = rice.Id, quantity = 500m, amounts = new { kcal = 1 } } },
                },
            },
        });

        Assert.Equal(650m, json.GetProperty("menu").GetProperty("meals")[0].GetProperty("totals").GetProperty("kcal").GetDecimal());
        Assert.Equal(650m, (await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Totals.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-017: thực đơn chưa có món → tổng ngày 0 mọi số
    [Fact]
    public async Task BR017_Menu_without_items_has_zero_day_totals()
    {
        var admin = await factory.AdminClientAsync();

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa tối"));

        Assert.Equal(MacroDto.Zero, saved.Menu.Totals);
        Assert.Equal(MacroDto.Zero, saved.Menu.Meals[0].Totals);
    }
}
