using System.Globalization;
using System.Text.Json.Nodes;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.TestSupport;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F15 — khớp thư viện, liều tập, lượng thực phẩm, kiểu buổi (Rule BR-f15-import-giao-an-claude-012…021).</summary>
[Binding]
public sealed class PlanImportLibrarySteps(PlanImportApi import, ExerciseApi exercises, FoodApi foods)
{
    private const string LibraryVideo = "https://www.youtube.com/watch?v=thuVien0001";

    /// <summary>Nhãn trường liều trong living doc → kind vấn đề / trường JSON của file.</summary>
    private static readonly IReadOnlyDictionary<string, string> DoseFields = new Dictionary<string, string>
    {
        ["reps"] = "reps", ["nghỉ"] = "rest", ["RIR"] = "rir", ["sets"] = "sets",
    };

    private string? _renamedCode;

    private static string EquipmentOf(string name) => ClaudePlanHtml.Standard().Exercises().Single(e => e.Name == name).Equipment;

    private JsonObject FileMeal(string food, string quantity, string meal = "Meal 1") =>
        import.FirstPhaseOnly().ClearMeals().AddMeal(ClaudePlan.Meal(meal, "", "", (quantity, food)));

    // @BR-f15-import-giao-an-claude-012
    [Given(@"^thư viện của coach có bài ""([^""]*)"" (?:chỉ với dụng cụ|dụng cụ) (\S+)( đang ẩn| đang hiện|)$")]
    public Task LibraryExercise(string name, string equipment, string state) =>
        import.AddExerciseAsync(name, equipment, hidden: state == " đang ẩn");

    // @BR-f15-import-giao-an-claude-012
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" với bài ""([^""]*)"" dụng cụ (\S+)$")]
    public void SessionWithExercise(string session, string exercise, string equipment) =>
        import.FirstPhaseOnly().SessionNamed(session)["exercises"] = new JsonArray(ClaudePlan.Exercise(exercise, equipment));

    // @BR-f15-import-giao-an-claude-012
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" dụng cụ (\S+)$")]
    public void FileExercise(string exercise, string equipment) => SessionWithExercise("Pull", exercise, equipment);

    // @BR-f15-import-giao-an-claude-012
    [Then(@"^bài ""([^""]*)"" khớp bài thư viện ""([^""]*)"" dụng cụ (\S+), đứng đầu buổi ""([^""]*)""$")]
    public void ExerciseMatched(string fileName, string library, string equipment, string session)
    {
        var row = import.OkPreview().Phases[0].Sessions.Single(s => s.Name == session).Exercises[0];
        Assert.Equal<(string?, string?, Guid?, string?)>((fileName, equipment, exercises.IdOf(library), library),
            (row.FileName, row.Equipment, row.ExerciseId, row.LibraryName));
    }

    // @BR-f15-import-giao-an-claude-012
    [Then(@"^bài ""([^""]*)"" chưa khớp thư viện$")]
    public void ExerciseUnmatched(string fileName) =>
        Assert.Contains(import.OkPreview().Unmatched, u => u.Kind == "exercise" && u.FileName == fileName);

    // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014
    [Given(@"^thư viện của coach có thực phẩm ""([^""]*)"" (đang hiện|đang ẩn)$")]
    public Task LibraryFood(string name, string state) => import.AddFoodAsync(name, "gram", hidden: state == "đang ẩn");

    // @BR-f15-import-giao-an-claude-013
    [Given(@"^thư viện của coach có thực phẩm ""([^""]*)"" nhưng không có ""([^""]*)""$")]
    public Task LibraryFoodWithout(string name, string missing)
    {
        import.NotInLibrary.Add(missing);
        return import.AddFoodAsync(name, "gram");
    }

    // @BR-f15-import-giao-an-claude-013
    [Given(@"^file giáo án Claude có món ""([^""]*)"" trong ""([^""]*)""$")]
    public void FoodInMeal(string food, string meal) => FileMeal(food, "150 gram", meal);

    // @BR-f15-import-giao-an-claude-013
    [Given(@"^file giáo án Claude có món ""([^""]*)""$")]
    public void Food(string food) => FileMeal(food, "150 gram");

    // @BR-f15-import-giao-an-claude-013
    [Then(@"^món ""([^""]*)"" khớp thực phẩm thư viện ""([^""]*)""$")]
    public void FoodMatched(string fileName, string library)
    {
        var item = import.OkPreview().Phases[0].Meals.SelectMany(m => m.Items).First(i => i.FileName == fileName);
        Assert.Equal<(Guid?, string?)>((foods.IdOf(library), library), (item.FoodId, item.LibraryName));
    }

    // @BR-f15-import-giao-an-claude-013
    [Then(@"^món ""([^""]*)"" chưa khớp thư viện$")]
    public void FoodUnmatched(string fileName) => Assert.Contains(import.OkPreview().Unmatched, u => u.Kind == "food" && u.FileName == fileName);

    // @BR-f15-import-giao-an-claude-014
    [Given(@"^file giáo án Claude có món ""([^""]*)"" trong ""([^""]*)"" và ""([^""]*)""$")]
    public void FoodInTwoMeals(string food, string first, string second) =>
        FileMeal(food, "150 gram", first).AddMeal(ClaudePlan.Meal(second, "", "", ("150 gram", food)));

    // @BR-f15-import-giao-an-claude-014
    [When(@"^coach import file đó cho học viên ""([^""]*)"", chọn ""([^""]*)"" cho ""([^""]*)""$")]
    public Task ImportChoosingFood(string student, string library, string fileName)
    {
        import.FoodChoices.Add((fileName, library));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^""([^""]*)"" và ""([^""]*)"" của phase nháp đều có món ""([^""]*)""$")]
    public async Task MealsHaveFood(string first, string second, string food)
    {
        var meals = (await import.OnlyCreatedAsync()).Menu.Meals;
        foreach (var name in new[] { first, second })
            Assert.Contains(meals.Single(m => m.Name == name).Items, i => i.Name == food && i.FoodId == foods.IdOf(food));
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^thư viện thực phẩm của coach không có thêm mục nào$")]
    public async Task NoNewFood() => Assert.Equal(import.FoodsBefore, await import.FoodCountAsync());

    // @BR-f15-import-giao-an-claude-014
    [Given(@"^thư viện của coach không có bài ""([^""]*)""$")]
    public void NoExercise(string name) => import.NotInLibrary.Add(name);

    // @BR-f15-import-giao-an-claude-014
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" với bài ""([^""]*)""$")]
    public void SessionWithUnknownExercise(string session, string exercise) =>
        import.FirstPhaseOnly().SessionNamed(session).AddExercise(ClaudePlan.Exercise(exercise, "Bodyweight"));

    // @BR-f15-import-giao-an-claude-014
    [When(@"^coach import file đó cho học viên ""([^""]*)"", bỏ ""([^""]*)""$")]
    public Task ImportDropping(string student, string fileName)
    {
        import.ExerciseChoices.Add((fileName, null));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^buổi ""([^""]*)"" của phase nháp không có bài ""([^""]*)""$")]
    public async Task SessionLacks(string session, string exercise)
    {
        var rows = (await import.OnlyCreatedAsync()).Sessions.Single(s => s.Name == session).Exercises;
        Assert.NotEmpty(rows);
        Assert.DoesNotContain(rows, e => e.Name == exercise);
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^thư viện bài tập của coach không có thêm bài nào$")]
    public async Task NoNewExercise() => Assert.Equal(import.ExercisesBefore, await import.ExerciseCountAsync());

    // @BR-f15-import-giao-an-claude-015
    [Given(@"^bài ""([^""]*)"" dụng cụ (\S+) trong thư viện có video khác video ghi trong file giáo án Claude$")]
    public Task LibraryVideoDiffers(string name, string equipment)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.NotEqual(LibraryVideo, import.FirstPhaseOnly().ExerciseNamed(name)["video"]!.GetValue<string>());
        return import.AddExerciseAsync(name, equipment, change: c => c with { VideoUrl = LibraryVideo });
    }

    // @BR-f15-import-giao-an-claude-015
    [Then(@"^bài ""([^""]*)"" trong phase nháp có video của thư viện$")]
    public async Task UsesLibraryVideo(string name)
    {
        var row = (await import.OnlyCreatedAsync()).Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == name);
        Assert.Equal((await exercises.GetAsync(name)).VideoUrl, row.VideoUrl);
        Assert.NotEqual(ClaudePlan.FileVideo, row.VideoUrl);
    }

    // @BR-f15-import-giao-an-claude-015
    [Given(@"^thực phẩm ""([^""]*)"" trong thư viện có macro khác macro ghi trong file giáo án Claude$")]
    public Task LibraryMacroDiffers(string name)
    {
        import.File = ClaudePlanHtml.Standard();
        var fileItem = import.FirstPhaseOnly()["nutrition"]!["meals"]!.AsArray().SelectMany(m => m!["items"]!.AsArray())
            .First(i => i![1]!.GetValue<string>() == name)!.AsArray();
        var fileMacro = new MacroDto((decimal)fileItem[5]!.GetValue<double>(), (decimal)fileItem[2]!.GetValue<double>(),
            (decimal)fileItem[3]!.GetValue<double>(), (decimal)fileItem[4]!.GetValue<double>());
        var libraryMacro = new MacroDto(130m, 28.2m, 0.3m, 2.7m);
        Assert.NotEqual(libraryMacro, fileMacro);
        return import.AddFoodAsync(name, "gram", change: c => c with { Kcal = libraryMacro.Kcal, Carb = libraryMacro.Carb, Fat = libraryMacro.Fat, Protein = libraryMacro.Protein });
    }

    // @BR-f15-import-giao-an-claude-015
    [Then(@"^món ""([^""]*)"" trong phase nháp tính theo macro của thư viện$")]
    public async Task UsesLibraryMacro(string name)
    {
        var item = (await import.OnlyCreatedAsync()).Menu.Meals.SelectMany(m => m.Items).First(i => i.Name == name);
        Assert.Equal(new MacroDto(130m, 28.2m, 0.3m, 2.7m), item.Per);
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với (reps|nghỉ|RIR|sets) ""([^""]*)""$")]
    public void ExerciseValue(string name, string field, string value) => import.FirstPhaseOnly().ExerciseNamed(name)[DoseFields[field]] = value;

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    [Then(@"^bài ""([^""]*)"" trong phase nháp có (reps|nghỉ|RIR|sets) (.+)$")]
    public async Task HasDose(string name, string field, string expected)
    {
        var row = (await import.OnlyCreatedAsync()).Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == name);
        if (import.Confirmations.Count == 0)
            Assert.DoesNotContain(import.OkPreview().Issues, i => i.Kind == DoseFields[field] && i.Where.EndsWith(name, StringComparison.Ordinal));
        var actual = field switch
        {
            "reps" => row.Reps,
            "RIR" => row.Rir,
            "sets" => row.Sets.ToString(CultureInfo.InvariantCulture),
            _ => $"{row.RestSeconds.ToString(CultureInfo.InvariantCulture)} giây",
        };
        Assert.Equal(expected, actual);
    }

    // @BR-f15-import-giao-an-claude-017
    [Then(@"^(reps|nghỉ|RIR|sets) của bài ""([^""]*)"" cần coach xác nhận, gợi ý (.+)$")]
    public void DoseIssue(string field, string name, string suggestion)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == DoseFields[field] && i.Where.EndsWith(name, StringComparison.Ordinal));
        Assert.Equal(suggestion.Replace(" giây", "", StringComparison.Ordinal), issue.Suggestion);
        Assert.False(issue.Confirmed);
    }

    // @BR-f15-import-giao-an-claude-017
    [Given(@"^thư viện có bài ""([^""]*)"" với RIR mặc định (\d)-(\d)$")]
    public Task LibraryRir(string name, int low, int high) =>
        import.AddExerciseAsync(name, EquipmentOf(name), change: c => c with { RirMin = low, RirMax = high });

    // @BR-f15-import-giao-an-claude-017
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với RIR để trống$")]
    public void BlankRir(string name) => import.FirstPhaseOnly().ExerciseNamed(name)["rir"] = "";

    // @BR-f15-import-giao-an-claude-017
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với RIR để trống, gợi ý (\d)-(\d)$")]
    public async Task BlankRirWithLibraryDefault(string name, int low, int high)
    {
        await LibraryRir(name, low, high);
        BlankRir(name);
    }

    // @BR-f15-import-giao-an-claude-017
    [When(@"^coach import file đó cho học viên ""([^""]*)"", sửa RIR của ""([^""]*)"" thành (\S+)$")]
    public Task ImportWithRir(string student, string name, string rir)
    {
        import.Confirmations.Add((i => i.Kind == "rir" && i.Where.EndsWith(name, StringComparison.Ordinal), rir));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" tính theo (gram|quả|muỗng|thìa|scoop)$")]
    public Task LibraryFoodUnit(string name, string unit) => import.AddFoodAsync(name, unit);

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    [Given(@"^file giáo án Claude có món ""([^""]*)"" (?:với lượng|lượng) ""([^""]*)""$")]
    public void FoodQuantity(string food, string quantity) => FileMeal(food, quantity);

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    [Then(@"^món ""([^""]*)"" trong phase nháp có lượng ([\d,]+) (gram|quả|muỗng|thìa|scoop)$")]
    public async Task HasQuantity(string food, string amount, string unit)
    {
        var item = (await import.OnlyCreatedAsync()).Menu.Meals.SelectMany(m => m.Items).Single(i => i.Name == food);
        if (import.Confirmations.Count == 0)
            Assert.DoesNotContain(import.OkPreview().Issues, i => i.Kind == "quantity" && i.Where.EndsWith(food, StringComparison.Ordinal));
        Assert.Equal((FoodApi.Number(amount), FoodApi.Units[unit]), (item.Quantity, item.Unit));
    }

    // @BR-f15-import-giao-an-claude-019
    [Then(@"^lượng món ""([^""]*)"" cần coach xác nhận, gợi ý ([\d,]+) (gram|quả|muỗng|thìa|scoop)$")]
    public void QuantityIssue(string food, string amount, string unit)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == "quantity" && i.Where.EndsWith(food, StringComparison.Ordinal));
        Assert.Equal<(decimal, string?)>((FoodApi.Number(amount), FoodApi.Units[unit]),
            (decimal.Parse(issue.Suggestion!, CultureInfo.InvariantCulture), issue.Unit));
    }

    // @BR-f15-import-giao-an-claude-019
    [Given(@"^file giáo án Claude có món ""([^""]*)"" lượng ""([^""]*)"", gợi ý (?:[\d,]+) gram$")]
    public async Task FoodWithSuggestion(string food, string quantity)
    {
        await import.AddFoodAsync(food, "gram");
        FileMeal(food, quantity);
    }

    // @BR-f15-import-giao-an-claude-019
    [When(@"^coach import file đó cho học viên ""([^""]*)"", sửa lượng ""([^""]*)"" thành ([\d,]+) gram$")]
    public Task ImportFixingQuantity(string student, string food, string amount) => ImportWithQuantity(student, food, amount);

    // @BR-f15-import-giao-an-claude-019
    [When(@"^coach import file đó cho học viên ""([^""]*)"", nhập lượng ""([^""]*)"" là ([\d,]+) gram$")]
    public Task ImportEnteringQuantity(string student, string food, string amount) => ImportWithQuantity(student, food, amount);

    // @BR-f15-import-giao-an-claude-020
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" mã ""([^""]*)""$")]
    public void SessionCode(string session, string code) => import.FirstPhaseOnly().SessionNamed(session)["code"] = code;

    // @BR-f15-import-giao-an-claude-020 @BR-f15-import-giao-an-claude-021
    [Then(@"^phase nháp có buổi ""([^""]*)"" kiểu (.+)$")]
    public async Task SessionType(string session, string type) =>
        Assert.Equal(type, (await import.OnlyCreatedAsync()).Sessions.Single(s => s.Name == session).Type);

    // @BR-f15-import-giao-an-claude-021
    [Given(@"^file giáo án Claude có buổi mã ""([^""]*)""$")]
    public void UnknownCode(string code) => import.FirstPhaseOnly().SessionNamed("Pull 2")["code"] = code;

    // @BR-f15-import-giao-an-claude-021
    [Then(@"^kiểu buổi của buổi mã ""([^""]*)"" cần coach xác nhận, gợi ý (.+)$")]
    public void TypeIssue(string code, string suggestion)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == "type" && i.FileValue == code);
        Assert.Equal(suggestion == "không có kiểu" ? null : suggestion, issue.Suggestion);
    }

    // @BR-f15-import-giao-an-claude-021
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" mã ""([^""]*)"", gợi ý không có kiểu$")]
    public void RenamedSession(string session, string code)
    {
        var target = import.FirstPhaseOnly().SessionNamed("Pull 2");
        target["name"] = session;
        target["code"] = code;
        _renamedCode = code;
    }

    // @BR-f15-import-giao-an-claude-021
    [When(@"^coach import file đó cho học viên ""([^""]*)"", chọn kiểu (\S+) cho buổi đó$")]
    public Task ImportWithType(string student, string type)
    {
        var code = _renamedCode ?? throw new InvalidOperationException("Scenario chưa nêu buổi nào.");
        import.Confirmations.Add((i => i.Kind == "type" && i.FileValue == code, type));
        return import.ImportAsync(student);
    }

    private Task ImportWithQuantity(string student, string food, string amount)
    {
        var value = FoodApi.Number(amount).ToString(CultureInfo.InvariantCulture);
        import.Confirmations.Add((i => i.Kind == "quantity" && i.Where.EndsWith(food, StringComparison.Ordinal), value));
        return import.ImportAsync(student);
    }
}
