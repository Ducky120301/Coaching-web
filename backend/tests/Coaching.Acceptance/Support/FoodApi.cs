using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>Gọi /api/admin/foods bằng phiên coach; nhớ Id thực phẩm theo tên trong scenario. Đọc KHÔNG ghi đè ctx.LastResponse.</summary>
public sealed class FoodApi(AcceptanceContext ctx, StudentApi coach)
{
    public const string Url = "/api/admin/foods";

    /// <summary>@ADR-f04-thu-vien-thuc-pham-003: nhãn nhóm trong living doc → mã enum API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Đạm"] = "Protein",
        ["Tinh bột"] = "Carb",
        ["Chất béo"] = "Fat",
        ["Trái cây"] = "Fruit",
        ["Rau"] = "Vegetable",
        ["Khác"] = "Other",
    };

    /// <summary>@ADR-f04-thu-vien-thuc-pham-003: nhãn đơn vị trong living doc → mã enum API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>
    {
        ["gram"] = "Gram",
        ["quả"] = "Piece",
        ["scoop"] = "Scoop",
        ["muỗng"] = "Spoon",
        ["thìa"] = "Teaspoon",
    };

    /// <summary>Số trong living doc dùng dấu phẩy thập phân: "2,6" → 2.6, "-1" → -1.</summary>
    public static decimal Number(string text) =>
        decimal.Parse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);

    /// <summary>@BR-f04-thu-vien-thuc-pham-005: cơ sở tính số liệu theo mã đơn vị — gram trên 100g, đơn vị khác trên 1 đơn vị.</summary>
    public static string BasisOf(string unitCode) => unitCode switch
    {
        "Gram" => "100g",
        "Piece" => "1 quả",
        "Scoop" => "1 scoop",
        "Spoon" => "1 muỗng",
        "Teaspoon" => "1 thìa",
        _ => throw new ArgumentOutOfRangeException(nameof(unitCode), unitCode, "Mã đơn vị không có trong living doc."),
    };

    public Dictionary<string, Guid> Ids { get; } = new();

    /// <summary>
    /// @BR-f04-thu-vien-thuc-pham-009 @BR-f05b-thuc-don-chi-tieu-049: thực phẩm của lần xoá trong scenario (chụp trước khi xoá) —
    /// câu "thư viện không còn thực phẩm …" của F04 đọc lại theo Id lúc xoá, dù câu xoá nằm ở lớp step nào.
    /// </summary>
    public Dictionary<string, FoodDetailDto> Deleted { get; } = new();

    public Guid IdOf(string name) =>
        Ids.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Scenario chưa tạo thực phẩm \"{name}\".");

    public static SaveFoodCommand Command(string? name, string? group, string? unit) =>
        new(name, group is null ? null : Groups[group], unit is null ? null : Units[unit], null, null, null, null, null);

    public async Task<HttpResponseMessage> TryCreateAsync(SaveFoodCommand command)
    {
        var response = await ctx.SendJsonAsync(HttpMethod.Post, Url, command, coach.AdminToken);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            var created = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
            Ids[created.Name] = created.Id;
        }
        return response;
    }

    public Task<HttpResponseMessage> TryCreateAsync(string? name, string? group, string? unit) =>
        TryCreateAsync(Command(name, group, unit));

    public async Task<FoodDetailDto> CreateOkAsync(string name, string group, string unit,
        Func<SaveFoodCommand, SaveFoodCommand>? change = null)
    {
        var command = Command(name, group, unit);
        var response = await TryCreateAsync(change is null ? command : change(command));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await GetAsync(name);
    }

    public async Task<HttpResponseMessage> TryGetAsync(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Url}/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coach.AdminToken);
        return await ctx.Client().SendAsync(request);
    }

    public async Task<FoodDetailDto> GetAsync(string name)
    {
        using var response = await TryGetAsync(IdOf(name));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
    }

    public static SaveFoodCommand ToCommand(FoodDetailDto d) =>
        new(d.Name, d.Group, d.Unit, d.Kcal, d.Carb, d.Fat, d.Protein, d.Version);

    /// <summary>PUT thực phẩm: đọc bản hiện tại, áp <paramref name="change"/>, gửi kèm version (mặc định: bản vừa đọc).</summary>
    public async Task<HttpResponseMessage> TryUpdateAsync(string name, Func<SaveFoodCommand, SaveFoodCommand> change,
        string? version = null)
    {
        var current = await GetAsync(name);
        var command = change(ToCommand(current)) with { Version = version ?? current.Version };
        var response = await ctx.SendJsonAsync(HttpMethod.Put, $"{Url}/{current.Id}", command, coach.AdminToken);
        if (response.IsSuccessStatusCode)
        {
            var saved = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
            Ids[saved.Name] = saved.Id;
        }
        return response;
    }

    // @BR-f04-thu-vien-thuc-pham-008
    public Task<HttpResponseMessage> TryHideAsync(string name) =>
        ctx.SendJsonAsync(HttpMethod.Post, $"{Url}/{IdOf(name)}/hide", null, coach.AdminToken);

    // @BR-f04-thu-vien-thuc-pham-008
    public Task<HttpResponseMessage> TryUnhideAsync(string name) =>
        ctx.SendJsonAsync(HttpMethod.Post, $"{Url}/{IdOf(name)}/unhide", null, coach.AdminToken);

    // @BR-f04-thu-vien-thuc-pham-009
    public Task<HttpResponseMessage> TryDeleteAsync(string name) =>
        ctx.SendJsonAsync(HttpMethod.Delete, $"{Url}/{IdOf(name)}", null, coach.AdminToken);

    /// <summary>Đặt thực phẩm ở trạng thái đã ẩn qua API ẩn.</summary>
    public async Task HideAsync(string name) =>
        Assert.Equal(HttpStatusCode.OK, (await TryHideAsync(name)).StatusCode);

    // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: group là nhãn trong living doc
    public async Task<IReadOnlyList<FoodListItemDto>> ListAsync(string? q = null, string? group = null, bool hidden = false)
    {
        var query = new List<string>();
        if (q is not null)
            query.Add($"q={Uri.EscapeDataString(q)}");
        if (group is not null)
            query.Add($"group={Groups[group]}");
        if (hidden)
            query.Add("hidden=true");

        var response = await ctx.GetAsync(query.Count == 0 ? Url : $"{Url}?{string.Join('&', query)}", coach.AdminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<FoodListItemDto>>())!;
    }

    public Task AssertErrorAsync(HttpStatusCode status, string code) => coach.AssertErrorAsync(status, code);
}
