using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Coaching.Application.Exercises.Commands;
using Coaching.Application.Foods.Commands;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Import;
using Coaching.Infrastructure.Persistence;
using Coaching.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F15 — import giáo án Claude trong một scenario: file đang soạn (<see cref="File"/>, hoặc <see cref="RawFile"/>), quyết định đã định
/// (phase, ngày, ánh xạ tên, xác nhận giá trị — khớp với bản xem trước theo tên trong file), bản xem trước và kết quả lần gọi gần nhất.
/// "Import" = thêm vào thư viện mọi bài / thực phẩm của file mà scenario không muốn vắng → xem trước → tạo với quyết định đã định.
/// </summary>
public sealed class PlanImportApi(AcceptanceContext ctx, StudentApi students, ExerciseApi exercises, FoodApi foods)
{
    public const string MuscleGroup = "Ngực";
    public const string FoodGroup = "Tinh bột";

    /// <summary>Mã đơn vị (ClaudePlanHtml.FoodsWithUnits) → nhãn đơn vị living doc (FoodApi.Units).</summary>
    public static readonly IReadOnlyDictionary<string, string> UnitLabels = new Dictionary<string, string>
    {
        ["Gram"] = "gram", ["Piece"] = "quả", ["Scoop"] = "scoop", ["Spoon"] = "muỗng", ["Teaspoon"] = "thìa",
    };

    private readonly HashSet<string> _exercises = new(StringComparer.Ordinal);
    private readonly HashSet<string> _foods = new(StringComparer.Ordinal);

    public ClaudePlanHtml File { get; set; } = ClaudePlanHtml.Standard();

    /// <summary>File không dựng từ <see cref="File"/> (Excel, HTML không có khối, khối hỏng, 6 MB); null = dùng File.</summary>
    public byte[]? RawFile { get; set; }

    /// <summary>Chỉ số phase được chọn; null = mọi phase.</summary>
    public IReadOnlyList<int>? Phases { get; set; }

    /// <summary>Ngày coach chọn; null = giữ ngày gợi ý của bản xem trước.</summary>
    public DateOnly? StartDate { get; set; }

    public bool WithoutStartDate { get; set; }

    /// <summary>Tên bài / thực phẩm (đã bỏ tiền tố) scenario muốn vắng khỏi thư viện.</summary>
    public HashSet<string> NotInLibrary { get; } = new(StringComparer.Ordinal);

    /// <summary>(tên trong file, tên thư viện chọn | null = bỏ).</summary>
    public List<(string FileName, string? LibraryName)> ExerciseChoices { get; } = [];

    public List<(string FileName, string? LibraryName)> FoodChoices { get; } = [];

    /// <summary>(vấn đề nào trong bản xem trước, giá trị coach xác nhận).</summary>
    public List<(Func<PlanImportIssueDto, bool> Match, string? Value)> Confirmations { get; } = [];

    /// <summary>@BR-f15-import-giao-an-claude-007: JSON các phase của lần import trước (để so "không đổi").</summary>
    public Dictionary<Guid, string> Earlier { get; } = new();

    public string? CurrentStudent { get; private set; }

    public string Student => CurrentStudent ?? throw new InvalidOperationException("Scenario chưa nạp / import file nào.");

    public HttpStatusCode? LastStatus { get; private set; }

    public string LastBody { get; private set; } = "";

    public PlanImportPreviewDto? Preview { get; private set; }

    public IReadOnlyList<Guid> Created { get; private set; } = [];

    public int PhasesBefore { get; private set; }

    public int ExercisesBefore { get; private set; }

    public int FoodsBefore { get; private set; }

    /// <summary>File một phase để step chỉnh — lần đầu: phase đầu của file chuẩn; các step sau của scenario chỉnh tiếp cùng phase đó.</summary>
    public JsonObject FirstPhaseOnly()
    {
        if (File.Phases.Count != 1)
        {
            File = ClaudePlanHtml.Standard();
            File.Phases.RemoveAt(1);
        }
        return File.Phases[0];
    }

    public async Task AddExerciseAsync(string name, string equipment, bool hidden = false,
        Func<SaveExerciseCommand, SaveExerciseCommand>? change = null)
    {
        await exercises.CreateOkAsync(name, MuscleGroup, equipment, change);
        _exercises.Add($"{name}|{equipment}");
        if (hidden)
            await exercises.HideAsync(name);
    }

    public async Task AddFoodAsync(string name, string unitLabel, bool hidden = false, Func<SaveFoodCommand, SaveFoodCommand>? change = null)
    {
        await foods.CreateOkAsync(name, FoodGroup, unitLabel, change);
        _foods.Add(name);
        if (hidden)
            await foods.HideAsync(name);
    }

    /// <summary>Thêm vào thư viện mọi bài / thực phẩm của file chưa có — trừ tên scenario muốn vắng và tên đã định ánh xạ / bỏ.</summary>
    public async Task EnsureLibraryAsync()
    {
        foreach (var (name, equipment) in File.Exercises())
        {
            if (!_exercises.Contains($"{name}|{equipment}") && !NotInLibrary.Contains(name)
                && !ExerciseChoices.Any(c => ClaudePlan.StripOrder(c.FileName) == name))
                await AddExerciseAsync(name, equipment);
        }
        foreach (var (name, unit) in File.FoodsWithUnits())
        {
            if (!_foods.Contains(name) && !NotInLibrary.Contains(name) && !FoodChoices.Any(c => c.FileName == name))
                await AddFoodAsync(name, UnitLabels[unit]);
        }
    }

    /// <summary>"Coach nạp file": xem trước với phase / ngày đã định (chưa có ánh xạ, xác nhận).</summary>
    public async Task<HttpResponseMessage> PreviewAsync(string student)
    {
        CurrentStudent = student;
        PhasesBefore = await PhaseCountAsync(student);
        var response = await PostAsync($"/api/admin/students/{students.Ids[student]}/phase-imports/preview",
            new PlanImportDecisions(Phases, WithoutStartDate ? null : StartDate, null, null, null));
        Preview = response.StatusCode == HttpStatusCode.OK
            ? JsonSerializer.Deserialize<PlanImportPreviewDto>(LastBody, JsonSerializerOptions.Web)
            : null;
        return response;
    }

    /// <summary>"Coach import": thư viện đủ → xem trước → tạo với quyết định đã định (khớp theo bản xem trước).</summary>
    public async Task<HttpResponseMessage> ImportAsync(string student)
    {
        await EnsureLibraryAsync();
        ExercisesBefore = await ExerciseCountAsync();
        FoodsBefore = await FoodCountAsync();
        await PreviewAsync(student);
        var response = await PostAsync($"/api/admin/students/{students.Ids[student]}/phase-imports", DecisionsFor(Preview));
        Created = response.StatusCode == HttpStatusCode.Created
            ? JsonSerializer.Deserialize<PlanImportCreatedDto>(LastBody, JsonSerializerOptions.Web)!.PhaseIds
            : [];
        return response;
    }

    public PlanImportPreviewDto OkPreview()
    {
        Assert.True(Preview is not null, $"Xem trước không thành công: {(int?)LastStatus} {LastBody}");
        return Preview!;
    }

    /// <summary>Lần gọi gần nhất trả ProblemDetails đúng mã HTTP + mã lỗi; trả bản sao JSON để đọc extensions.</summary>
    public JsonElement Problem(HttpStatusCode status, string code)
    {
        Assert.Equal(status, LastStatus);
        using var json = JsonDocument.Parse(LastBody);
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        return json.RootElement.Clone();
    }

    public async Task<PhaseDetailDto> GetPhaseAsync(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/phases/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<IReadOnlyList<PhaseDetailDto>> CreatedPhasesAsync()
    {
        Assert.True(LastStatus == HttpStatusCode.Created, $"Import không tạo được phase: {(int?)LastStatus} {LastBody}");
        var created = new List<PhaseDetailDto>(Created.Count);
        foreach (var id in Created)
            created.Add(await GetPhaseAsync(id));
        return created;
    }

    public async Task<PhaseDetailDto> OnlyCreatedAsync() => Assert.Single(await CreatedPhasesAsync());

    public Task<int> PhaseCountAsync(string student) =>
        ScalarAsync($"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [StudentId] = {students.Ids[student]}");

    public Task<int> ExerciseCountAsync() => ScalarAsync($"SELECT COUNT(*) AS [Value] FROM [Exercises]");

    public Task<int> FoodCountAsync() => ScalarAsync($"SELECT COUNT(*) AS [Value] FROM [Foods]");

    private PlanImportDecisions DecisionsFor(PlanImportPreviewDto? preview)
    {
        DateOnly? start = WithoutStartDate ? null : StartDate ?? preview?.SuggestedStartDate;
        if (preview is null)
            return new PlanImportDecisions(Phases, start, null, null, null);
        return new PlanImportDecisions(Phases, start,
            ExerciseChoices.Select(c => new PlanImportExerciseChoice(KeyOf(preview, "exercise", c.FileName),
                c.LibraryName is null ? null : exercises.IdOf(c.LibraryName))).ToList(),
            FoodChoices.Select(c => new PlanImportFoodChoice(KeyOf(preview, "food", c.FileName),
                c.LibraryName is null ? null : foods.IdOf(c.LibraryName))).ToList(),
            Confirmations.Select(c => new PlanImportConfirmation(Assert.Single(preview.Issues, i => c.Match(i)).Id, c.Value)).ToList());
    }

    private static string KeyOf(PlanImportPreviewDto preview, string kind, string fileName) =>
        Assert.Single(preview.Unmatched, u => u.Kind == kind && u.FileName == fileName).Key;

    private async Task<HttpResponseMessage> PostAsync(string url, PlanImportDecisions decisions)
    {
        using var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(RawFile ?? File.ToBytes());
        part.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        content.Add(part, "file", "giao-an-claude.html");
        content.Add(new StringContent(JsonSerializer.Serialize(decisions, JsonSerializerOptions.Web)), "decisions");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        var response = await ctx.Client().SendAsync(request);
        ctx.LastResponse = response;
        LastStatus = response.StatusCode;
        LastBody = await response.Content.ReadAsStringAsync();
        return response;
    }

    private async Task<int> ScalarAsync(FormattableString sql)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.SqlQuery<int>(sql).SingleAsync();
    }
}
