using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.TestSupport;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F15 — chỉ tiêu, check-in, bổ sung, ghi chú, bữa, tất cả hoặc không (Rule BR-f15-import-giao-an-claude-022…031).</summary>
[Binding]
public sealed class PlanImportOutcomeSteps(PlanImportApi import, PhaseApi phases, ExerciseApi exercises, FoodApi foods)
{
    private const string StrangeFood = "Thực phẩm lạ";

    private static readonly IReadOnlyDictionary<string, string> TargetFields = new Dictionary<string, string>
    {
        ["bước chân"] = "steps", ["nước"] = "water", ["muối"] = "salt",
    };

    private static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Trước tập"] = "PreWorkout", ["Sau tập"] = "PostWorkout", ["Vitamin"] = "Vitamin", ["Vi chất"] = "Micronutrient",
    };

    /// <summary>"12.000" (dấu chấm nhóm nghìn của living doc) → 12000.</summary>
    private static decimal Thousands(string text) =>
        decimal.Parse(text.Replace(".", "", StringComparison.Ordinal), NumberStyles.None, CultureInfo.InvariantCulture);

    // @BR-f15-import-giao-an-claude-022
    [Given(@"^file giáo án Claude có phase với chỉ tiêu bước chân ""([^""]*)"", nước ""([^""]*)"", muối ""([^""]*)""$")]
    public void Targets(string steps, string water, string salt) => import.FirstPhaseOnly().SetTargets(steps, water, salt);

    // @BR-f15-import-giao-an-claude-022
    [Then(@"^phase nháp có chỉ tiêu bước chân ([\d.]+)–([\d.]+) bước, nước ([\d,]+) lít, muối ([\d,]+) gram$")]
    public async Task HasTargets(string from, string to, string water, string salt)
    {
        var targets = (await import.OnlyCreatedAsync()).Targets;
        Assert.Equal(new TargetDto("Range", Thousands(from), Thousands(to)), targets.Steps);
        Assert.Equal(new TargetDto("Exact", FoodApi.Number(water), null), targets.Water);
        Assert.Equal(new TargetDto("Exact", FoodApi.Number(salt), null), targets.Salt);
    }

    // @BR-f15-import-giao-an-claude-022
    [Given(@"^file giáo án Claude có phase không có chỉ tiêu ngủ$")]
    public void NoSleepTarget()
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Null(import.FirstPhaseOnly()["targets"]!["sleep"]);
    }

    // @BR-f15-import-giao-an-claude-022
    [Then(@"^phase nháp không có chỉ tiêu ngủ$")]
    public async Task HasNoSleepTarget() => Assert.Null((await import.OnlyCreatedAsync()).Targets.Sleep);

    // @BR-f15-import-giao-an-claude-023
    [Given(@"^file giáo án Claude có phase với chỉ tiêu (bước chân|nước|muối) ""([^""]*)""$")]
    public void OneTarget(string field, string value) => import.FirstPhaseOnly()["targets"]![TargetFields[field]] = value;

    // @BR-f15-import-giao-an-claude-023
    [Then(@"^chỉ tiêu (bước chân|nước|muối) cần coach xác nhận, gợi ý (.+)$")]
    public void TargetIssue(string field, string suggestion)
    {
        var issue = Assert.Single(import.OkPreview().Issues,
            i => i.Kind == "target" && i.Id.EndsWith("." + TargetFields[field], StringComparison.Ordinal));
        var range = Regex.Match(suggestion, @"^([\d.]+)–([\d.]+) bước$");
        var expected = suggestion == "để trống"
            ? null
            : range.Success
                ? $"{Thousands(range.Groups[1].Value).ToString(CultureInfo.InvariantCulture)}-{Thousands(range.Groups[2].Value).ToString(CultureInfo.InvariantCulture)}"
                : suggestion;
        Assert.Equal(expected, issue.Suggestion);
    }

    // @BR-f15-import-giao-an-claude-024
    [Then(@"^phase nháp yêu cầu check-in cân nặng, bước chân, giấc ngủ và mức tuân thủ$")]
    public async Task DefaultCheckIn() =>
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, (await import.OnlyCreatedAsync()).CheckInMetrics.Select(m => m.Code));

    // @BR-f15-import-giao-an-claude-025
    [Given(@"^file giáo án Claude có thực phẩm bổ sung ""([^""]*)"" liều ""([^""]*)"" trong nhóm ""([^""]*)""$")]
    public void Supplement(string name, string dose, string title) =>
        import.FirstPhaseOnly().ClearSupplementGroups().AddSupplementGroup(ClaudePlan.SupplementGroup(title, (name, dose)));

    // @BR-f15-import-giao-an-claude-025
    [Then(@"^phase nháp có thực phẩm bổ sung ""([^""]*)"" liều ""([^""]*)"" thuộc nhóm (.+)$")]
    public async Task HasSupplement(string name, string dose, string group)
    {
        var supplement = Assert.Single((await import.OnlyCreatedAsync()).Supplements);
        Assert.Equal<(string, string?, string)>((name, dose, Groups[group]), (supplement.Name, supplement.Dose, supplement.Group));
    }

    // @BR-f15-import-giao-an-claude-026
    [Given(@"^file giáo án Claude có thực phẩm bổ sung ""([^""]*)"" trong nhóm ""([^""]*)""$")]
    public void SupplementWithoutDose(string name, string title) => Supplement(name, "1 serving", title);

    // @BR-f15-import-giao-an-claude-026
    [When(@"^coach import file đó cho học viên ""([^""]*)"", chọn nhóm (.+) cho ""([^""]*)""$")]
    public Task ImportWithGroup(string student, string group, string name)
    {
        var code = Groups[group];
        import.Confirmations.Add((i => i.Kind == "group" && i.Where.Contains(name, StringComparison.Ordinal), code));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-026
    [Then(@"^phase nháp có thực phẩm bổ sung ""([^""]*)"" thuộc nhóm (.+)$")]
    public async Task SupplementGroup(string name, string group) =>
        Assert.Equal(Groups[group], (await import.OnlyCreatedAsync()).Supplements.Single(s => s.Name == name).Group);

    // @BR-f15-import-giao-an-claude-027
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với ghế ""([^""]*)"", kiểu cầm ""([^""]*)"", ghi chú ""([^""]*)""$")]
    public void ExerciseNotes(string name, string bench, string grip, string note) =>
        import.FirstPhaseOnly().SessionNamed("Push")["exercises"] =
            new JsonArray(ClaudePlan.Exercise($"A. {name}", "Dumbbell", bench: bench, grip: grip, note: note));

    // @BR-f15-import-giao-an-claude-027
    [Then(@"^bài ""([^""]*)"" trong phase nháp có ghi chú ""([^""]*)""$")]
    public async Task HasNote(string name, string note) =>
        Assert.Equal(note, (await import.OnlyCreatedAsync()).Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == name).Note);

    // @BR-f15-import-giao-an-claude-027
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với ghi chú gộp dài (\d+) ký tự$")]
    public void LongNote(string name, int length) => import.FirstPhaseOnly().ExerciseNamed(name)["note"] = new string('n', length);

    // @BR-f15-import-giao-an-claude-027
    [Then(@"^ghi chú bài ""([^""]*)"" cần coach xác nhận, gợi ý 500 ký tự đầu$")]
    public void NoteIssue(string name)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == "note" && i.Where.EndsWith(name, StringComparison.Ordinal));
        Assert.Equal(issue.FileValue![..500], issue.Suggestion);
    }

    // @BR-f15-import-giao-an-claude-028
    [Given(@"^file giáo án Claude có thực đơn ""([^""]*)"" không ghi giờ và ""([^""]*)"" (\d\d:\d\d)–(\d\d:\d\d)$")]
    public void Meals(string untimed, string timed, string start, string end) =>
        import.FirstPhaseOnly().ClearMeals()
            .AddMeal(ClaudePlan.Meal(untimed, "", "", ("25 gram", "Hạnh nhân")))
            .AddMeal(ClaudePlan.Meal(timed, start, end, ("150 gram", "Cơm trắng")));

    // @BR-f15-import-giao-an-claude-028
    [Then(@"^thực đơn phase nháp có bữa ""([^""]*)"" không có giờ và bữa ""([^""]*)"" (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task HasMeals(string untimed, string timed, string start, string end) =>
        Assert.Equal(new (string, string?, string?)[] { (untimed, null, null), (timed, start, end) },
            (await import.OnlyCreatedAsync()).Menu.Meals.Select(m => (m.Name, m.StartTime, m.EndTime)));

    // @BR-f15-import-giao-an-claude-029
    [Given(@"^coach có file giáo án Claude với ""([^""]*)"" đã xử lý xong$")]
    public void FirstPhaseReady(string name)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(name, import.File.PhaseNames()[0]);
    }

    // @BR-f15-import-giao-an-claude-029
    [Given(@"^""([^""]*)"" còn (một tên thực phẩm chưa khớp chưa xử lý|một lượng thực phẩm chưa xác nhận|một kiểu buổi chưa xác nhận|một nhóm bổ sung chưa chọn)$")]
    public void PhaseStillOpen(string name, string item)
    {
        var phase = import.File.Phases.Single(p => p["name"]!.GetValue<string>() == name);
        switch (item)
        {
            case "một tên thực phẩm chưa khớp chưa xử lý":
                import.NotInLibrary.Add(StrangeFood);
                phase.AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("100 gram", StrangeFood)));
                break;
            case "một lượng thực phẩm chưa xác nhận":
                phase.AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("80-90 gram", "Cơm trắng")));
                break;
            case "một kiểu buổi chưa xác nhận":
                phase.SessionNamed("Upper 1")["code"] = "UPPER 1";
                break;
            default:
                phase.AddSupplementGroup(ClaudePlan.SupplementGroup("Intra-workout", ("BCAA", "5 gram")));
                break;
        }
    }

    // @BR-f15-import-giao-an-claude-029
    [Then(@"^import bị từ chối, nêu mục chưa xử lý của ""([^""]*)""$")]
    public void RejectedWithOpenItems(string name)
    {
        var problem = import.Problem(HttpStatusCode.BadRequest, "planimport.unresolved");
        var index = import.File.PhaseNames().ToList().IndexOf(name);
        var pending = problem.GetProperty("pending").EnumerateArray().Select(e => e.GetString()!).ToList();
        var unmatched = problem.GetProperty("unmatched").EnumerateArray().Select(e => e.GetString()!).ToList();
        Assert.NotEmpty(pending.Concat(unmatched));
        Assert.All(pending, id => Assert.StartsWith($"p{index}.", id, StringComparison.Ordinal));
        Assert.All(unmatched, key => Assert.Equal(LibraryNameKey.For(StrangeFood), key));
    }

    // @BR-f15-import-giao-an-claude-030
    [Given(@"^coach đã nạp file giáo án Claude có bài ""([^""]*)"" và món ""([^""]*)"" khớp thư viện$")]
    public async Task LoadedWithMatches(string exercise, string food)
    {
        import.File = ClaudePlanHtml.Standard();
        import.FirstPhaseOnly();
        await import.EnsureLibraryAsync();
        Assert.Equal(HttpStatusCode.OK, (await import.PreviewAsync(phases.Student)).StatusCode);
        var preview = import.OkPreview().Phases[0];
        Assert.Contains(preview.Sessions.SelectMany(s => s.Exercises), e => e.LibraryName == exercise);
        Assert.Contains(preview.Meals.SelectMany(m => m.Items), i => i.LibraryName == food);
    }

    // @BR-f15-import-giao-an-claude-030
    [Given(@"^sau đó bài ""([^""]*)"" và thực phẩm ""([^""]*)"" bị ẩn trong thư viện$")]
    public async Task HiddenAfterPreview(string exercise, string food)
    {
        await exercises.HideAsync(exercise);
        await foods.HideAsync(food);
    }

    // @BR-f15-import-giao-an-claude-030
    [Then(@"^import bị từ chối, báo cả ""([^""]*)"" và ""([^""]*)"" không còn trong thư viện$")]
    public void LibraryChanged(string first, string second)
    {
        var names = import.Problem(HttpStatusCode.BadRequest, "planimport.library_changed")
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();
        Assert.Contains(first, names);
        Assert.Contains(second, names);
    }

    // @BR-f15-import-giao-an-claude-031
    [Given(@"^coach có file giáo án Claude có phase tên dài (\d+) ký tự và (\d+) tuần$")]
    public void LongNameManyWeeks(int length, int weeks)
    {
        import.File = ClaudePlanHtml.Standard();
        var phase = import.FirstPhaseOnly();
        phase["name"] = new string('P', length);
        phase["weeks"] = weeks;
    }

    // @BR-f15-import-giao-an-claude-031
    [Then(@"^import bị từ chối, báo cả tên phase quá 100 ký tự và số tuần ngoài 1–52$")]
    public void Violations()
    {
        var codes = import.Problem(HttpStatusCode.BadRequest, "planimport.invalid_content")
            .GetProperty("violations").EnumerateArray().Select(v => v.GetProperty("code").GetString()).ToList();
        Assert.Contains("phase.name_too_long", codes);
        Assert.Contains("phase.weeks_out_of_range", codes);
    }
}
