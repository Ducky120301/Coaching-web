using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Foods;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class PlanImportAnalyzerNutritionTests
{
    private readonly ImportTestLibrary _library = new(Guid.NewGuid());

    private async Task<PlanImportAnalysis> AnalyzeAsync(ClaudePlanHtml html, PlanImportDecisions? decisions = null) =>
        PlanImportAnalyzer.Analyze(ClaudePlanReader.Read(html.ToBytes()).Value, decisions ?? PlanImportDecisions.None, await _library.IndexAsync());

    // @ADR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-024: chốt thực đơn gốc; check-in là bộ mặc định
    [Fact]
    public async Task ADR006_Imported_phase_pins_its_menu_and_uses_the_default_check_in()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var command = (await AnalyzeAsync(html)).Selected[0].Command;

        Assert.True(command.PinOriginalMenu);
        Assert.Equal(new string?[] { "Weight", "Steps", "Sleep", "Adherence" }, command.CheckInMetrics!);
    }

    // @BR-f15-import-giao-an-claude-028 @BR-f15-import-giao-an-claude-018: tên, giờ, thứ tự món theo file; lượng đúng đơn vị nhận nguyên
    [Fact]
    public async Task BR028_Meals_keep_their_name_times_and_item_order()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);
        var almond = _library.Foods.Foods.Single(f => f.Name == "Hạnh nhân");
        var rice = _library.Foods.Foods.Single(f => f.Name == "Cơm trắng");
        var egg = _library.Foods.Foods.Single(f => f.Name == "Trứng gà (quả lớn ~50g)");

        var meals = (await AnalyzeAsync(html)).Selected[0].Command.Meals!;

        Assert.Equal<(string?, string?, string?)>(("Wake Up Meal", null, null), (meals[0]!.Name, meals[0]!.StartTime, meals[0]!.EndTime));
        Assert.Equal<(string?, string?, string?)>(("Meal 1", "07:00", "08:00"), (meals[1]!.Name, meals[1]!.StartTime, meals[1]!.EndTime));
        Assert.Equal(new (Guid, decimal?)[] { (almond.Id, 25m) }, meals[0]!.Items!.Select(i => (i!.FoodId, i.Quantity)));
        Assert.Equal(new (Guid, decimal?)[] { (rice.Id, 150m), (egg.Id, 3m) }, meals[1]!.Items!.Select(i => (i!.FoodId, i.Quantity)));
    }

    // @BR-f15-import-giao-an-claude-019: lượng dạng khoảng chờ xác nhận, rồi dùng lượng coach xác nhận
    [Fact]
    public async Task BR019_Range_quantity_waits_for_confirmation_then_uses_the_confirmed_amount()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].ClearMeals().AddMeal(ClaudePlan.Meal("Meal 1", "", "", ("80-90 gram", "Rau xanh")));
        html.Phases.RemoveAt(1);
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.m0.i0.qty", "80")] });

        var issue = Assert.Single(open.Issues);
        Assert.Equal<(string, string, string?, string?, string?)>(("p0.m0.i0.qty", "quantity", "80-90 gram", "85", "Gram"),
            (issue.Id, issue.Kind, issue.FileValue, issue.Suggestion, issue.Unit));
        Assert.Empty(done.Pending);
        Assert.Equal(80m, done.Selected[0].Command.Meals![0]!.Items![0]!.Quantity);
    }

    // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014: món chưa khớp → coach chọn thực phẩm thư viện cho tên đó
    [Fact]
    public async Task BR014_Food_chosen_for_an_unmatched_name_is_used_with_its_library_unit()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].ClearMeals().AddMeal(ClaudePlan.Meal("Meal 3", "", "", ("150 gram", "Ức gà đã nấu chín")));
        html.Phases.RemoveAt(1);
        _library.AddAll(html, "Ức gà đã nấu chín");
        var chicken = _library.AddFood("Ức gà (cân sống)");

        var open = await AnalyzeAsync(html);
        var name = Assert.Single(open.Unmatched);
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Foods = [new PlanImportFoodChoice(name.Key, chicken.Id)] });

        Assert.Equal(("food", "Ức gà đã nấu chín", UnmatchedReasons.Missing), (name.Kind, name.FileName, name.Reason));
        var item = Assert.Single(done.Selected[0].Command.Meals![0]!.Items!)!;
        Assert.Equal((chicken.Id, (decimal?)150m), (item.FoodId, item.Quantity));
    }

    // @BR-f15-import-giao-an-claude-025 @BR-f15-import-giao-an-claude-026: nhóm theo tiêu đề; tiêu đề lạ → coach chọn
    [Fact]
    public async Task BR026_Unknown_supplement_group_needs_a_choice()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].AddSupplementGroup(ClaudePlan.SupplementGroup("Intra-workout", ("BCAA", "5 gram")));
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.sup.4.group", "PreWorkout")] });

        Assert.Equal(new string?[] { "PreWorkout", "PostWorkout", "Vitamin", "Micronutrient", null },
            open.Selected[0].Command.Supplements!.Select(s => s!.Group));
        var issue = Assert.Single(open.Issues);
        Assert.Equal(("p0.sup.4.group", "group", 4), (issue.Id, issue.Kind, issue.Options!.Count));
        Assert.Equal(new SupplementCommand("BCAA", "5 gram", "PreWorkout", null), done.Selected[0].Command.Supplements![4]);
    }

    // @BR-f15-import-giao-an-claude-022 @BR-f15-import-giao-an-claude-023: chỉ tiêu rõ được nhập; không rõ có gợi ý; ngủ, cân nặng để trống
    [Fact]
    public async Task BR023_Clear_targets_are_taken_and_unclear_ones_are_suggested()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].SetTargets("12,000–15,000 · tuần 7–8: 13,500–16,500", "3.5 lít", "5 gram");
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html);

        Assert.Equal(new TargetsCommand(new TargetCommand("Range", 10000m, 12000m), null, new TargetCommand("Exact", 3m, null),
            new TargetCommand("Exact", 5m, null), null), analysis.Selected[0].Command.Targets);
        var issue = Assert.Single(analysis.Issues);
        Assert.Equal<(string, string?)>(("p1.target.steps", "12000-15000"), (issue.Id, issue.Suggestion));
        Assert.Equal(new PlanImportTargetsDto("10000-12000", "3", "5"), analysis.Phases[0].View.Targets);
    }
    // @BR-f15-import-giao-an-claude-028: giờ bữa không đọc được → vấn đề "time" (không gợi ý), chờ coach; xác nhận HH:mm → dùng giờ đó
    [Fact]
    public async Task BR028_Unreadable_meal_time_is_an_issue_until_the_coach_confirms_a_time()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["nutrition"]!["meals"]![1]!["time"]![0] = "sáng";
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var issue = Assert.Single(open.Issues);
        var invalid = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.m1.start", "sáng")] });
        var confirmed = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.m1.start", "7:15")] });

        Assert.Equal(("p0.m1.start", ImportIssueKinds.Time, "sáng", (string?)null, false), (issue.Id, issue.Kind, issue.FileValue, issue.Suggestion, issue.Confirmed));
        Assert.Equal("Phase 2: Accumulation 2 · Meal 1", issue.Where);
        Assert.Null(open.Selected[0].Command.Meals![1]!.StartTime);
        Assert.False(Assert.Single(invalid.Issues).Confirmed);
        Assert.True(Assert.Single(confirmed.Issues).Confirmed);
        Assert.Equal<(string?, string?)>(("07:15", "08:00"), (confirmed.Selected[0].Command.Meals![1]!.StartTime, confirmed.Selected[0].Command.Meals![1]!.EndTime));
        Assert.Equal("07:15", confirmed.Phases[0].View.Meals[1].StartTime);
        Assert.Empty(confirmed.Violations);
    }
}
