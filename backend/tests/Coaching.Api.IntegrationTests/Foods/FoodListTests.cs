using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodListTests(ApiFactory factory)
{
    private static string Tag() => Guid.NewGuid().ToString("N");

    private static async Task<List<FoodListItemDto>> ListAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<FoodListItemDto>>($"{FoodRequests.Url}{query}"))!;

    private static string[] Names(IEnumerable<FoodListItemDto> rows) => rows.Select(r => r.Name).ToArray();

    // @BR-f04-thu-vien-thuc-pham-008: danh sách/tìm mặc định không có thực phẩm đã ẩn; hidden=true chỉ có thực phẩm đã ẩn
    [Fact]
    public async Task BR008_Hidden_food_is_only_in_the_hidden_list()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"Cam {tag}", "Fruit");
        var apple = await FoodRequests.CreateAsync(admin, $"Táo {tag}", "Fruit");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{apple.Id}/hide", null)).StatusCode);

        Assert.Equal(new[] { $"Cam {tag}" }, Names(await ListAsync(admin, $"?q={tag}")));
        var hidden = Assert.Single(await ListAsync(admin, $"?q={tag}&hidden=true"));
        Assert.Equal(($"Táo {tag}", true), (hidden.Name, hidden.IsHidden));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{apple.Id}/unhide", null)).StatusCode);
        Assert.Equal(new[] { $"Cam {tag}", $"Táo {tag}" }, Names(await ListAsync(admin, $"?q={tag}")));
    }

    // @BR-f04-thu-vien-thuc-pham-010 @ADR-f04-thu-vien-thuc-pham-002: một phần tên, không phân biệt hoa/thường và dấu
    [Fact]
    public async Task BR010_Search_by_part_of_the_name_ignores_case_and_marks()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"Ức gà {tag} (cân sống)");
        await FoodRequests.CreateAsync(admin, $"Ức gà bỏ da – USDA {tag}");
        await FoodRequests.CreateAsync(admin, $"Chuối {tag} (bỏ vỏ)", "Fruit");

        Assert.Equal(new[] { $"Ức gà {tag} (cân sống)" }, Names(await ListAsync(admin, $"?q={Uri.EscapeDataString($"UC GA {tag}")}")));
        Assert.Equal(new[] { $"Chuối {tag} (bỏ vỏ)" }, Names(await ListAsync(admin, $"?q={Uri.EscapeDataString($"chuoi {tag}")}")));
        Assert.Equal(new[] { $"Ức gà bỏ da – USDA {tag}" },
            Names(await ListAsync(admin, $"?q={Uri.EscapeDataString($"bo da - usda {tag}")}")));
        Assert.Equal(3, (await ListAsync(admin, $"?q={tag}")).Count);
    }

    // @BR-f04-thu-vien-thuc-pham-010: từ khoá không khớp → rỗng
    [Fact]
    public async Task BR010_Keyword_without_match_returns_empty()
    {
        var admin = await factory.AdminClientAsync();

        Assert.Empty(await ListAsync(admin, $"?q={Uri.EscapeDataString($"sầu riêng xyz {Tag()}")}"));
    }

    // @BR-f04-thu-vien-thuc-pham-011: nhóm + từ khoá kết hợp (AND); mã nhóm không phân biệt hoa/thường
    [Fact]
    public async Task BR011_Group_and_keyword_combine()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"Cá hồi nuôi {tag}", "Protein");
        await FoodRequests.CreateAsync(admin, $"Cá rô phi {tag}", "Protein");
        await FoodRequests.CreateAsync(admin, $"Cam {tag}", "Fruit");
        await FoodRequests.CreateAsync(admin, $"Cải bó xôi {tag}", "Vegetable");

        Assert.Equal(new[] { $"Cá hồi nuôi {tag}", $"Cá rô phi {tag}" }, Names(await ListAsync(admin, $"?group=Protein&q={tag}")));
        Assert.Equal(new[] { $"Cải bó xôi {tag}" }, Names(await ListAsync(admin, $"?group=vegetable&q={tag}")));
        Assert.Empty(await ListAsync(admin, $"?group=Fat&q={tag}"));
    }

    // @BR-f04-thu-vien-thuc-pham-010: sắp theo tên; mỗi dòng có nhóm, đơn vị, số liệu (null = không tính macro)
    [Fact]
    public async Task BR010_List_is_sorted_by_name_and_carries_nutrition()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"B Whey {tag}", "Protein", "Scoop",
            c => c with { Kcal = 92m, Carb = 0m, Fat = 0m, Protein = 23m });
        await FoodRequests.CreateAsync(admin, $"A Muối hồng {tag}", "Other", "Gram");

        var rows = await ListAsync(admin, $"?q={tag}");

        Assert.Equal(new[] { $"A Muối hồng {tag}", $"B Whey {tag}" }, Names(rows));
        Assert.Equal(("Other", "Gram", (decimal?)null), (rows[0].Group, rows[0].Unit, rows[0].Kcal));
        Assert.Equal(("Protein", "Scoop", 92m, 23m, false),
            (rows[1].Group, rows[1].Unit, rows[1].Kcal!.Value, rows[1].Protein!.Value, rows[1].IsHidden));
    }

    // @BR-f04-thu-vien-thuc-pham-011 @ADR-f04-thu-vien-thuc-pham-003: nhóm ngoài 6 nhóm → 400 request.invalid
    [Fact]
    public async Task BR011_Unknown_group_is_rejected()
    {
        var response = await (await factory.AdminClientAsync()).GetAsync($"{FoodRequests.Url}?group=Drinks");

        await FoodRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "request.invalid");
    }

    // NFR-f04-thu-vien-thuc-pham-002: danh sách chỉ có thực phẩm của coach đang đăng nhập; học viên 403
    [Fact]
    public async Task List_contains_only_the_coachs_own_foods()
    {
        var tag = Tag();
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await FoodRequests.CreateAsync(other, $"Riêng {tag}");
        var admin = await factory.AdminClientAsync();
        await FoodRequests.CreateAsync(admin, $"Của admin {tag}");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(new[] { $"Của admin {tag}" }, Names(await ListAsync(admin, $"?q={tag}")));
        Assert.Equal(new[] { $"Riêng {tag}" }, Names(await ListAsync(other, $"?q={tag}")));
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"{FoodRequests.Url}?q={tag}")).StatusCode);
    }
}
