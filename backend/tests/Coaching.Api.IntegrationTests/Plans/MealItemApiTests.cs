using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Coaching.Api.IntegrationTests.Plans.PhaseMenuRequests;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class MealItemApiTests(ApiFactory factory)
{
    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: món mới — server chụp tên/nhóm/đơn vị/số liệu từ thư viện
    [Fact]
    public async Task BR010_New_item_is_returned_with_the_library_snapshot()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà");

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(chicken.Id, 200)));

        var item = Assert.Single(MealNamed(saved, "Bữa trưa").Items);
        Assert.Equal((chicken.Id, chicken.Name, "Protein", "Gram", 200m, 1), (item.FoodId, item.Name, item.Group, item.Unit, item.Quantity, item.Position));
        Assert.Equal(new MacroDto(165m, 0m, 3.6m, 22.5m), item.Per);
    }

    // @BR-f05b-thuc-don-chi-tieu-010: sửa tên/Protein rồi ẩn thực phẩm trong thư viện → món đã có không đổi, vẫn còn trong thực đơn
    [Fact]
    public async Task BR010_Library_edits_and_hiding_do_not_change_the_menu()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà");
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(chicken.Id, 200)));

        Assert.Equal(HttpStatusCode.OK, (await FoodRequests.UpdateAsync(admin, chicken,
            c => c with { Name = FoodRequests.UniqueName("Ức gà phi lê"), Protein = 23m })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{chicken.Id}/hide", null)).StatusCode);

        var meal = MealNamed(phase, "Bữa trưa");
        var again = await SaveMenuOkAsync(admin, phase, Keep(meal, KeepItem(meal.Items[0])));
        var read = await PhaseRequests.GetAsync(admin, phase.Id);

        foreach (var item in new[] { MealNamed(again, "Bữa trưa").Items[0], MealNamed(read, "Bữa trưa").Items[0] })
        {
            Assert.Equal((meal.Items[0].Id, chicken.Name), (item.Id, item.Name));
            Assert.Equal(22.5m, item.Per!.Protein);
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-008 NFR-f05b-thuc-don-chi-tieu-002: thực phẩm ẩn / của coach khác / không có → 400 plan.food_unavailable
    // (cả thêm mới và đổi món), thực đơn không đổi
    [Fact]
    public async Task BR008_Hidden_foreign_or_unknown_food_cannot_be_added_or_swapped_to()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà");
        var hidden = await FoodAsync(admin, "Tôm");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{hidden.Id}/hide", null)).StatusCode);
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);
        var foreign = await FoodAsync(other, "Riêng");
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(chicken.Id, 200)));
        var meal = MealNamed(phase, "Bữa trưa");

        foreach (var id in new[] { hidden.Id, foreign.Id, Guid.NewGuid() })
        {
            var added = await TrySaveMenuAsync(admin, phase, Keep(meal, KeepItem(meal.Items[0]), Item(id, 100)));
            await PhaseRequests.AssertProblemAsync(added, HttpStatusCode.BadRequest, "plan.food_unavailable");
            Assert.Equal("Thực phẩm không có trong thư viện hoặc đang ẩn.", await PhaseRequests.TitleAsync(added));

            var swapped = await TrySaveMenuAsync(admin, phase, Keep(meal, KeepItem(meal.Items[0], foodId: id)));
            await PhaseRequests.AssertProblemAsync(swapped, HttpStatusCode.BadRequest, "plan.food_unavailable");
        }

        var item = Assert.Single(MealNamed(await PhaseRequests.GetAsync(admin, phase.Id), "Bữa trưa").Items);
        Assert.Equal((chicken.Id, 200m), (item.FoodId, item.Quantity));
    }

    // @BR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-006: cùng thực phẩm hai lần trong bữa; thứ tự món giữ khi lưu và đổi được
    [Fact]
    public async Task BR009_BR006_Repeated_food_and_item_order_are_kept()
    {
        var admin = await factory.AdminClientAsync();
        var almond = await FoodAsync(admin, "Hạnh nhân", "Fat");
        var egg = await FoodAsync(admin, "Trứng gà", "Protein", "Piece", 72m, 0.4m, 4.8m, 6.3m);
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin),
            Meal("Bữa sáng", null, null, Item(almond.Id, 10), Item(egg.Id, 2), Item(almond.Id, 20)));
        var items = MealNamed(phase, "Bữa sáng").Items;
        Assert.Equal(new[] { 10m, 2m, 20m }, items.Select(i => i.Quantity));

        var reordered = await SaveMenuOkAsync(admin, phase,
            Keep(MealNamed(phase, "Bữa sáng"), KeepItem(items[1]), KeepItem(items[2]), KeepItem(items[0])));

        var read = MealNamed(await PhaseRequests.GetAsync(admin, phase.Id), "Bữa sáng").Items;
        Assert.Equal(new[] { items[1].Id, items[2].Id, items[0].Id }, read.Select(i => i.Id));
        Assert.Equal(new[] { 1, 2, 3 }, read.Select(i => i.Position));
        Assert.Equal(MealNamed(reordered, "Bữa sáng").Items.Select(i => i.Id), read.Select(i => i.Id));
    }

    // @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012: lượng kiểm theo đơn vị bản chụp, câu chữ theo đơn vị
    [Theory]
    [InlineData("Gram", "150.5", "Lượng tính theo gram là số nguyên lớn hơn 0.")]
    [InlineData("Gram", "0", "Lượng tính theo gram là số nguyên lớn hơn 0.")]
    [InlineData("Piece", "1.3", "Lượng tính theo quả là bội số của 0,5 lớn hơn 0.")]
    [InlineData("Spoon", "0", "Lượng tính theo muỗng là bội số của 0,5 lớn hơn 0.")]
    public async Task BR011_BR012_Invalid_quantity_is_rejected_with_the_unit_message(string unit, string quantity, string title)
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodAsync(admin, "Món", "Other", unit);
        var phase = await NewPhaseAsync(admin);

        var response = await TrySaveMenuAsync(admin, phase,
            Meal("Bữa sáng", null, null, Item(food.Id, decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture))));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "menu.quantity_invalid");
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Empty((await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-010: thực phẩm không tính macro → per null
    [Fact]
    public async Task BR010_Food_without_nutrition_is_snapshotted_as_no_macro()
    {
        var admin = await factory.AdminClientAsync();
        var salt = await FoodAsync(admin, "Muối hồng", "Other", "Gram", null, null, null, null);

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(salt.Id, 2)));

        Assert.Null(Assert.Single(MealNamed(saved, "Bữa trưa").Items).Per);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm bị xoá giữa lúc kiểm và lúc ghi → FK 547 FK_PhaseMealItems_Foods_FoodId → 400 plan.food_unavailable
    [Fact]
    public async Task ADR012_Food_deleted_while_saving_maps_to_food_unavailable()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodAsync(admin, "Cơm trắng", "Carb");
        var phase = await NewPhaseAsync(admin);
        await using var host = ExerciseRequests.WithRace<MealItem>(factory, new Race(), _ => true, (sp, item) =>
            sp.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Foods] WHERE [Id] = {item.FoodId}"));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await TrySaveMenuAsync(racing, phase, Meal("Bữa trưa", null, null, Item(food.Id, 250)));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.food_unavailable");
        Assert.Empty((await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012: FK tới Exercises vẫn map plan.exercise_unavailable (mặc định cũ không đổi)
    [Fact]
    public async Task ADR012_Exercise_deleted_while_saving_still_maps_to_exercise_unavailable()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"));
        var phase = await NewPhaseAsync(admin);
        await using var host = ExerciseRequests.WithRace<SessionExercise>(factory, new Race(), _ => true, (sp, row) =>
            sp.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Exercises] WHERE [Id] = {row.ExerciseId}"));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await SaveAsync(racing, phase,
            [new { name = "Legs", weekday = 0, exercises = new[] { new { exerciseId = exercise.Id } } }]);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.exercise_unavailable");
    }
}
