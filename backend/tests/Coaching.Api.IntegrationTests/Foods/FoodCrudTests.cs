using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;
using Coaching.Domain.Foods;
using Coaching.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodCrudTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code) =>
        FoodRequests.AssertProblemAsync(response, status, code);

    // @ADR-f04-thu-vien-thuc-pham-001 @ADR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-001: thêm → 201 + Location,
    // tên đã trim, nhóm/đơn vị trả mã enum, chưa có số liệu, có version; GET trả đúng bản đó
    [Fact]
    public async Task ADR001_Created_food_round_trips_with_group_unit_and_version()
    {
        var admin = await factory.AdminClientAsync();
        var name = Name("Cơm trắng");

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command($"  {name} ", "Carb", "Gram"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
        Assert.Equal($"{FoodRequests.Url}/{created.Id}", response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.Equal(name, created.Name);
        Assert.Equal(("Carb", "Gram"), (created.Group, created.Unit));
        Assert.Equal(new decimal?[] { null, null, null, null }, new[] { created.Kcal, created.Carb, created.Fat, created.Protein });
        Assert.False(created.IsHidden);
        Assert.NotEmpty(created.Version);
        Assert.Equal(created, await FoodRequests.GetAsync(admin, created.Id));
    }

    // @BR-f04-thu-vien-thuc-pham-001: đúng 100 ký tự lưu được; 101 ký tự → không lưu
    [Fact]
    public async Task BR001_Name_of_101_characters_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var name100 = $"{Guid.NewGuid():N}{new string('x', 68)}";

        Assert.Equal(100, (await FoodRequests.CreateAsync(admin, name100)).Name.Length);
        var response = await admin.PostAsJsonAsync(FoodRequests.Url,
            FoodRequests.Command($"{Guid.NewGuid():N}{new string('x', 69)}"));
        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "food.name_too_long");
    }

    // @BR-f04-thu-vien-thuc-pham-001: tên trống hoặc chỉ khoảng trắng → báo thiếu tên
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task BR001_Blank_name_is_rejected(string? name)
    {
        var admin = await factory.AdminClientAsync();

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(name));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "food.name_required");
    }

    // @BR-f04-thu-vien-thuc-pham-003 @ADR-f04-thu-vien-thuc-pham-003: không có nhóm → food.group_required; nhóm ngoài 6 nhóm
    // (kể cả số) → request.invalid; mã nhóm không phân biệt hoa/thường
    [Fact]
    public async Task BR003_Group_is_required_and_must_be_one_of_the_six()
    {
        var admin = await factory.AdminClientAsync();

        foreach (var missing in new[] { null, "", "  " })
            await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Chuối"), missing)),
                HttpStatusCode.BadRequest, "food.group_required");
        foreach (var wrong in new[] { "Drinks", "Đồ uống", "1", "-1" })
            await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Chuối"), wrong)),
                HttpStatusCode.BadRequest, "request.invalid");
        Assert.Equal("Fruit", (await FoodRequests.CreateAsync(admin, Name("Chuối (bỏ vỏ)"), "fruit")).Group);
    }

    // @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: không có đơn vị → food.unit_required; đơn vị ngoài 5 → request.invalid
    [Fact]
    public async Task BR004_Unit_is_required_and_must_be_one_of_the_five()
    {
        var admin = await factory.AdminClientAsync();

        await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Trứng gà"), unit: null)),
            HttpStatusCode.BadRequest, "food.unit_required");
        foreach (var wrong in new[] { "Trai", "trái", "Kg", "2" })
            await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Trứng gà"), unit: wrong)),
                HttpStatusCode.BadRequest, "request.invalid");
        foreach (var unit in Enum.GetNames<FoodUnit>())
            Assert.Equal(unit, (await FoodRequests.CreateAsync(admin, Name($"Đơn vị {unit}"), unit: unit)).Unit);
    }

    // @BR-f04-thu-vien-thuc-pham-002: tên viết khác (hoa/thường, dấu, khoảng trắng, gạch) → 409, không gợi ý bỏ ẩn
    [Fact]
    public async Task BR002_Same_name_written_differently_is_duplicate()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Guid.NewGuid().ToString("N");
        await FoodRequests.CreateAsync(admin, $"Cá ngừ – hộp {tag}");

        var duplicate = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command($"  CA   ngu - HOP {tag} "));

        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "food.duplicate");
        using var json = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync());
        Assert.Equal("Đã có thực phẩm cùng tên.", json.RootElement.GetProperty("title").GetString());
        Assert.False(json.RootElement.TryGetProperty("hiddenFoodId", out _));
    }

    // @BR-f04-thu-vien-thuc-pham-002: trùng chỉ theo tên — khác đơn vị tính vẫn là trùng ("Whey" scoop vs gram)
    [Fact]
    public async Task BR002_Same_name_with_another_unit_is_duplicate()
    {
        var admin = await factory.AdminClientAsync();
        var whey = await FoodRequests.CreateAsync(admin, Name("Whey"), "Protein", "Scoop");

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(whey.Name, "Protein", "Gram"));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "food.duplicate");
    }

    // @BR-f04-thu-vien-thuc-pham-002: trùng một thực phẩm đang ẩn → 409 kèm Id thực phẩm đó để gợi ý bỏ ẩn
    [Fact]
    public async Task BR002_Duplicate_of_a_hidden_food_points_to_it()
    {
        var admin = await factory.AdminClientAsync();
        var hidden = await FoodRequests.CreateAsync(admin, Name("Tôm"));
        await FoodRequests.HideInDatabaseAsync(factory, hidden.Id);

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(hidden.Name.Replace("Tôm", "tom")));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "food.duplicate");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(hidden.Id, json.RootElement.GetProperty("hiddenFoodId").GetGuid());
    }

    // @BR-f04-thu-vien-thuc-pham-002: đổi tên A thành tên của B → 409, A giữ tên cũ; đổi hoa/thường tên của chính nó → lưu được
    [Fact]
    public async Task BR002_Renaming_onto_another_food_is_rejected_but_own_case_change_is_kept()
    {
        var admin = await factory.AdminClientAsync();
        var tilapia = await FoodRequests.CreateAsync(admin, Name("cá rô phi"));
        var cod = await FoodRequests.CreateAsync(admin, Name("Cá tuyết"));

        var clash = await FoodRequests.UpdateAsync(admin, cod, c => c with { Name = tilapia.Name.ToUpperInvariant() });
        await AssertProblemAsync(clash, HttpStatusCode.Conflict, "food.duplicate");
        Assert.Equal(cod.Name, (await FoodRequests.GetAsync(admin, cod.Id)).Name);

        var own = await FoodRequests.UpdateAsync(admin, tilapia, c => c with { Name = tilapia.Name.Replace("cá rô phi", "Cá rô phi") });
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.StartsWith("Cá rô phi ", (await own.Content.ReadFromJsonAsync<FoodDetailDto>())!.Name);
    }

    // @BR-f04-thu-vien-thuc-pham-002: coach B thêm "Ức gà" khi coach A đã có "Ức gà" → được (trùng chỉ trong thư viện của coach)
    [Fact]
    public async Task BR002_Another_coach_may_use_the_same_name()
    {
        var admin = await factory.AdminClientAsync();
        var mine = await FoodRequests.CreateAsync(admin, Name("Ức gà"));
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);

        var theirs = await FoodRequests.CreateAsync(other, mine.Name);

        Assert.NotEqual(mine.Id, theirs.Id);
    }

    // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: hai request cùng tên đua nhau qua bước kiểm trùng →
    // chỉ mục duy nhất chặn, 409 thay vì 500
    [Fact]
    public async Task BR002_Create_losing_the_unique_race_returns_409()
    {
        var race = new Race();
        await using var host = ExerciseRequests.WithRace<Food>(factory, race,
            f => f.Name.StartsWith("Race ", StringComparison.Ordinal),
            async (sp, f) =>
            {
                var db = sp.GetRequiredService<AppDbContext>();
                db.Foods.Add(Food.Create(f.CoachId, f.Name, f.Group, f.Unit));
                await db.SaveChangesAsync();
            });
        var admin = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Race")));

        Assert.True(race.Happened, "Giả lập đua không chạy");
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "food.duplicate");
    }

    // @BR-f04-thu-vien-thuc-pham-002: 2 request song song → 1 tạo, 1 bị báo trùng
    [Fact]
    public async Task BR002_Two_parallel_creates_produce_one_food()
    {
        var admin = await factory.AdminClientAsync();
        var command = FoodRequests.Command(Name("Song song"));

        var responses = await Task.WhenAll(
            admin.PostAsJsonAsync(FoodRequests.Url, command),
            admin.PostAsJsonAsync(FoodRequests.Url, command));

        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict },
            responses.Select(r => r.StatusCode).OrderBy(s => (int)s).ToArray());
    }

    // @BR-f04-thu-vien-thuc-pham-014: lưu dựa trên phiên bản cũ → 409 food.version_conflict, giữ bản của lần lưu trước
    [Fact]
    public async Task BR014_Stale_version_is_rejected_and_keeps_the_previous_save()
    {
        var admin = await factory.AdminClientAsync();
        var original = await FoodRequests.CreateAsync(admin, Name("Cơm trắng"), "Carb");

        var first = await FoodRequests.UpdateAsync(admin, original, c => c with { Group = "Other" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.NotEqual(original.Version, (await first.Content.ReadFromJsonAsync<FoodDetailDto>())!.Version);

        var stale = await FoodRequests.UpdateAsync(admin, original, c => c with { Group = "Protein" });

        await AssertProblemAsync(stale, HttpStatusCode.Conflict, "food.version_conflict");
        using (var json = JsonDocument.Parse(await stale.Content.ReadAsStringAsync()))
            Assert.Equal("Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.",
                json.RootElement.GetProperty("title").GetString());
        Assert.Equal("Other", (await FoodRequests.GetAsync(admin, original.Id)).Group);
    }

    // @BR-f04-thu-vien-thuc-pham-014
    [Fact]
    public async Task BR014_Update_without_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Cơm trắng"), "Carb");

        var response = await FoodRequests.UpdateAsync(admin, food, c => c with { Version = null });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "food.version_required");
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004: PUT đổi nhóm/đơn vị; thiếu nhóm khi sửa → 400
    [Fact]
    public async Task BR003_BR004_Update_reclassifies_the_food()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Trứng gà"), "Other", "Gram");

        var response = await FoodRequests.UpdateAsync(admin, food, c => c with { Group = "Protein", Unit = "Piece" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
        Assert.Equal(("Protein", "Piece"), (saved.Group, saved.Unit));
        await AssertProblemAsync(await FoodRequests.UpdateAsync(admin, saved, c => c with { Group = null }),
            HttpStatusCode.BadRequest, "food.group_required");
    }

    [Fact]
    public async Task Unknown_food_is_404()
    {
        var response = await (await factory.AdminClientAsync()).GetAsync($"{FoodRequests.Url}/{Guid.NewGuid()}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "food.not_found");
    }

    // NFR-f04-thu-vien-thuc-pham-002: học viên không gọi được API thư viện thực phẩm
    [Fact]
    public async Task Student_cannot_use_the_food_api()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Cơm trắng"), "Carb");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"{FoodRequests.Url}/{food.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync(FoodRequests.Url, FoodRequests.ToCommand(food))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await student.PutAsJsonAsync($"{FoodRequests.Url}/{food.Id}", FoodRequests.ToCommand(food))).StatusCode);
    }

    // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác → 404, không bị đổi
    [Fact]
    public async Task Coach_cannot_read_or_change_another_coachs_food()
    {
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var theirs = await FoodRequests.CreateAsync(other, Name("Riêng"));
        var admin = await factory.AdminClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{FoodRequests.Url}/{theirs.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{FoodRequests.Url}/{theirs.Id}",
            FoodRequests.Command("Bị sửa") with { Version = theirs.Version })).StatusCode);
        Assert.Equal(theirs.Name, (await FoodRequests.GetAsync(other, theirs.Id)).Name);
    }
}
