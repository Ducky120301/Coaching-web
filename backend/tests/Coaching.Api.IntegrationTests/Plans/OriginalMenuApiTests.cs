using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Application.Foods;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class OriginalMenuApiTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static Task<FoodDetailDto> FoodAsync(HttpClient admin, string label, string group, decimal kcal, decimal carb,
        decimal fat, decimal protein) =>
        FoodRequests.CreateAsync(admin, Name(label), group, "Gram",
            c => c with { Kcal = kcal, Carb = carb, Fat = fat, Protein = protein });

    private static object NewItem(Guid foodId, decimal quantity) => new { foodId, quantity };

    private static object NewMeal(string name, params object[] items) => new { name, items };

    private static object KeepItem(MealItemDto i) =>
        new { id = i.Id, originalItemId = i.OriginalItemId, foodId = i.FoodId, quantity = i.Quantity };

    private static object KeepMeal(MealDto m, IEnumerable<object>? items = null) => new
    {
        id = m.Id, originalMealId = m.OriginalMealId, name = m.Name, startTime = m.StartTime, endTime = m.EndTime,
        items = items ?? m.Items.Select(KeepItem),
    };

    /// <summary>"Về thực đơn gốc" như web (restoreOriginal): không Id hiện tại, mang lineage = Id bản gốc.</summary>
    private static IEnumerable<object> Restore(MenuDto original) => original.Meals.Select(m => (object)new
    {
        originalMealId = m.Id, name = m.Name, startTime = m.StartTime, endTime = m.EndTime,
        items = m.Items.Select(i => new { originalItemId = i.Id, foodId = i.FoodId, quantity = i.Quantity }),
    });

    private static Task<HttpResponseMessage> PutAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object>? meals,
        bool? pin = null) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name, startDate = phase.StartDate, weeks = phase.Weeks, sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal, scheduleNote = phase.ScheduleNote, version = phase.Version, meals, pinOriginalMenu = pin,
        });

    private static async Task<PhaseDetailDto> PutOkAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object>? meals,
        bool? pin = null)
    {
        var response = await PutAsync(admin, phase, meals, pin);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    private sealed record Foods(FoodDetailDto UcGa, FoodDetailDto CaTrang, FoodDetailDto ComTrang, FoodDetailDto HanhNhan,
        FoodDetailDto Chuoi);

    private static async Task<Foods> FoodsAsync(HttpClient admin) => new(
        await FoodAsync(admin, "Ức gà", "Protein", 120m, 0m, 2.6m, 22.5m),
        await FoodAsync(admin, "Cá trắng", "Protein", 90m, 0m, 1m, 19.6m),
        await FoodAsync(admin, "Cơm trắng", "Carb", 130m, 28.7m, 0.3m, 2.7m),
        await FoodAsync(admin, "Hạnh nhân", "Fat", 579m, 21.6m, 49.9m, 21.2m),
        await FoodAsync(admin, "Chuối (bỏ vỏ)", "Fruit", 89m, 22.8m, 0.3m, 1.1m));

    /// <summary>Phase mới: Bữa sáng 07:00–08:00 (Hạnh nhân 20) · Bữa trưa (Ức gà 200, Cơm trắng 250), đã chốt gốc.</summary>
    private static async Task<PhaseDetailDto> PinnedAsync(HttpClient admin, Foods f) =>
        await PutOkAsync(admin, await NewPhaseAsync(admin), [
            new { name = "Bữa sáng", startTime = "07:00", endTime = "08:00", items = new[] { NewItem(f.HanhNhan.Id, 20) } },
            NewMeal("Bữa trưa", NewItem(f.UcGa.Id, 200), NewItem(f.ComTrang.Id, 250)),
        ], pin: true);

    private static IEnumerable<MealItemDto> Items(MenuDto menu) => menu.Meals.SelectMany(m => m.Items);

    // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: PUT pinOriginalMenu → originalMenu đúng bữa/giờ/món/lượng/thứ tự,
    // lineage trỏ vào bản chép, không đánh dấu gì
    [Fact]
    public async Task BR023_Pin_returns_the_original_menu_and_marks_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);

        var saved = await PinnedAsync(admin, f);

        var original = Assert.IsType<MenuDto>(saved.OriginalMenu);
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, original.Meals.Select(m => m.Name));
        Assert.Equal(("07:00", "08:00"), (original.Meals[0].StartTime, original.Meals[0].EndTime));
        Assert.Equal(new[] { (f.UcGa.Id, 200m, 1), (f.ComTrang.Id, 250m, 2) },
            original.Meals[1].Items.Select(i => (i.FoodId, i.Quantity, i.Position)));
        Assert.Equal(original.Meals.Select(m => (Guid?)m.Id), saved.Menu.Meals.Select(m => m.OriginalMealId));
        Assert.Equal(Items(original).Select(i => (Guid?)i.Id), Items(saved.Menu).Select(i => i.OriginalItemId));
        Assert.All(original.Meals, m => Assert.Null(m.OriginalMealId));
        Assert.All(Items(original), i => Assert.Null(i.OriginalItemId));
        Assert.DoesNotContain(saved.Menu.Meals, m => m.DiffersFromOriginal);
        Assert.DoesNotContain(Items(saved.Menu), i => i.DiffersFromOriginal);
        Assert.Equal(saved.Menu.Totals, original.Totals);
    }

    // @BR-f05b-thuc-don-chi-tieu-023: lưu không cờ giữ bản gốc; chốt lại thay bản cũ (Ức gà 200 → Cá trắng 230), dòng gốc cũ bị xoá
    [Fact]
    public async Task BR023_Save_without_pin_keeps_the_original_and_pinning_again_replaces_it()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var swapped = pinned.Menu.Meals.Select(m => KeepMeal(m, m.Items.Select(i => i.FoodId == f.UcGa.Id
            ? new { id = i.Id, originalItemId = i.OriginalItemId, foodId = f.CaTrang.Id, quantity = 230m }
            : KeepItem(i))));

        var kept = await PutOkAsync(admin, pinned, swapped);
        Assert.Contains(Items(kept.OriginalMenu!), i => i.FoodId == f.UcGa.Id && i.Quantity == 200);
        Assert.True(Items(kept.Menu).Single(i => i.FoodId == f.CaTrang.Id).DiffersFromOriginal);

        var repinned = await PutOkAsync(admin, kept, null, pin: true);
        Assert.Equal(new[] { (f.CaTrang.Id, 230m), (f.ComTrang.Id, 250m) },
            repinned.OriginalMenu!.Meals[1].Items.Select(i => (i.FoodId, i.Quantity)));
        Assert.DoesNotContain(Items(repinned.OriginalMenu), i => i.FoodId == f.UcGa.Id);
        Assert.DoesNotContain(Items(repinned.Menu), i => i.DiffersFromOriginal);
        Assert.Equal(3, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseOriginalMealItems] i JOIN [PhaseOriginalMeals] m ON m.[Id] = i.[OriginalMealId] WHERE m.[PhaseId] = {pinned.Id}"));
    }

    // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @ADR-f05b-thuc-don-chi-tieu-007: cờ do server tính khi GET/PUT
    [Fact]
    public async Task BR024_BR025_Server_marks_changed_added_and_dropped()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var (breakfast, lunch) = (pinned.Menu.Meals[0], pinned.Menu.Meals[1]);

        var saved = await PutOkAsync(admin, pinned, [
            KeepMeal(breakfast, []),
            KeepMeal(lunch, lunch.Items.Select(i => i.FoodId == f.ComTrang.Id
                ? new { id = i.Id, originalItemId = i.OriginalItemId, foodId = i.FoodId, quantity = 200m }
                : KeepItem(i))),
            NewMeal("Bữa khuya", NewItem(f.Chuoi.Id, 100)),
        ]);

        var reopened = await PhaseRequests.GetAsync(admin, saved.Id);
        Assert.Equal(new[] { true, false, false }, reopened.Menu.Meals.Select(m => m.DiffersFromOriginal));
        Assert.Equal(new[] { (f.UcGa.Id, false), (f.ComTrang.Id, true), (f.Chuoi.Id, true) },
            Items(reopened.Menu).Select(i => (i.FoodId, i.DiffersFromOriginal)));
    }

    // @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-003 nhánh (b): về gốc sau khi thư viện sửa Protein và ẩn thực phẩm →
    // món dùng bản chụp lúc chốt, hết đánh dấu
    [Fact]
    public async Task BR027_Restore_uses_the_pinned_snapshot_after_library_edit_and_hide()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var changed = await PutOkAsync(admin, pinned, [NewMeal("Bữa khuya", NewItem(f.CaTrang.Id, 230))]);
        var edited = await FoodRequests.UpdateAsync(admin, await FoodRequests.GetAsync(admin, f.UcGa.Id),
            c => c with { Kcal = 124m, Protein = 23m });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{f.UcGa.Id}/hide", null)).StatusCode);

        var restored = await PutOkAsync(admin, changed, Restore(changed.OriginalMenu!));

        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, restored.Menu.Meals.Select(m => m.Name));
        var ucGa = Items(restored.Menu).Single(i => i.FoodId == f.UcGa.Id);
        Assert.Equal((f.UcGa.Name, 22.5m, 200m), (ucGa.Name, ucGa.Per!.Protein, ucGa.Quantity));
        Assert.DoesNotContain(restored.Menu.Meals, m => m.DiffersFromOriginal);
        Assert.DoesNotContain(Items(restored.Menu), i => i.DiffersFromOriginal);
    }

    // @ADR-f05b-thuc-don-chi-tieu-008: lineage lạ / thuộc bữa gốc khác coi như null → thực phẩm ẩn bị từ chối, phase giữ nguyên
    [Fact]
    public async Task ADR008_Foreign_lineage_falls_back_to_the_library()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{f.UcGa.Id}/hide", null)).StatusCode);
        var lunchUcGa = pinned.OriginalMenu!.Meals[1].Items[0];

        var foreign = new
        {
            originalMealId = pinned.OriginalMenu.Meals[0].Id, name = "Bữa sáng",
            items = new[] { new { originalItemId = lunchUcGa.Id, foodId = f.UcGa.Id, quantity = 200m } },
        };
        await PhaseRequests.AssertProblemAsync(await PutAsync(admin, pinned, [foreign]), HttpStatusCode.BadRequest,
            "plan.food_unavailable");

        var stray = new
        {
            originalMealId = Guid.NewGuid(), name = "Bữa sáng",
            items = new[] { new { originalItemId = Guid.NewGuid(), foodId = f.ComTrang.Id, quantity = 100m } },
        };
        var saved = await PutOkAsync(admin, await PhaseRequests.GetAsync(admin, pinned.Id), [stray]);
        Assert.Null(saved.Menu.Meals[0].OriginalMealId);
        Assert.Null(saved.Menu.Meals[0].Items[0].OriginalItemId);
        Assert.True(saved.Menu.Meals[0].Items[0].DiffersFromOriginal);
    }

    /// <summary>Đổi thực phẩm của món đang là <paramref name="from"/> sang <paramref name="to"/>, giữ Id + lineage (như web "Lưu nháp").</summary>
    private static IEnumerable<object> SwapRow(PhaseDetailDto phase, Guid from, Guid to) =>
        phase.Menu.Meals.Select(m => KeepMeal(m, m.Items.Select(i => i.FoodId == from
            ? new { id = i.Id, originalItemId = i.OriginalItemId, foodId = to, quantity = i.Quantity }
            : KeepItem(i))));

    // @ADR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-008: nhánh (a) đổi món về thực phẩm gốc đã ẩn → từ chối,
    // không lấy bản chụp lúc chốt
    [Fact]
    public async Task ADR003_Swapping_a_row_back_to_a_hidden_original_food_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var swapped = await PutOkAsync(admin, pinned, SwapRow(pinned, f.UcGa.Id, f.CaTrang.Id));
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{f.UcGa.Id}/hide", null)).StatusCode);

        await PhaseRequests.AssertProblemAsync(await PutAsync(admin, swapped, SwapRow(swapped, f.CaTrang.Id, f.UcGa.Id)),
            HttpStatusCode.BadRequest, "plan.food_unavailable");
    }

    // @ADR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-010: nhánh (a) đổi món về thực phẩm gốc đã sửa → bản chụp hiện tại
    // của thư viện, không lấy bản chụp lúc chốt
    [Fact]
    public async Task ADR003_Swapping_a_row_back_to_an_edited_original_food_takes_the_current_library_snapshot()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var swapped = await PutOkAsync(admin, pinned, SwapRow(pinned, f.UcGa.Id, f.CaTrang.Id));
        var edited = await FoodRequests.UpdateAsync(admin, await FoodRequests.GetAsync(admin, f.UcGa.Id),
            c => c with { Kcal = 124m, Protein = 23m });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);

        var back = await PutOkAsync(admin, swapped, SwapRow(swapped, f.CaTrang.Id, f.UcGa.Id));

        var ucGa = Items(back.Menu).Single(i => i.FoodId == f.UcGa.Id);
        Assert.Equal((23m, 124m), (ucGa.Per!.Protein, ucGa.Per.Kcal));
    }

    // @BR-f05b-thuc-don-chi-tieu-026 NFR-f05b-thuc-don-chi-tieu-003: phase chưa chốt → originalMenu null, không đánh dấu
    [Fact]
    public async Task BR026_Phase_without_original_has_null_original_and_no_marks()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var phase = await NewPhaseAsync(admin);
        Assert.Null(phase.OriginalMenu);

        var saved = await PutOkAsync(admin, phase, [NewMeal("Bữa trưa", NewItem(f.UcGa.Id, 200), NewItem(f.Chuoi.Id, 100))]);

        Assert.Null(saved.OriginalMenu);
        Assert.DoesNotContain(Items(saved.Menu), i => i.DiffersFromOriginal);
        Assert.DoesNotContain(saved.Menu.Meals, m => m.DiffersFromOriginal);
    }
}
