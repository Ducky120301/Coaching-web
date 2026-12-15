using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseContentDiffTests
{
    private static readonly ExerciseSnapshot Msp = new("Machine shoulder press", "Vai", "Machine", null);
    private static readonly ExerciseSnapshot FacePull = new("Face pull", "Vai sau", "Cable", null);
    private static readonly FoodSnapshot UcGa = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, null);

    private static PhaseContent Base() => new("Phase 2", "Recomp", null, 4,
        [new SessionContent(Guid.NewGuid(), "Push", SessionType.Push, null, 60, null, 0,
            [new SessionExerciseContent(Guid.NewGuid(), Guid.NewGuid(), Msp, new PlanDose(3, "8-10", "1-2", 120), null)])],
        [], [], [], ActivityTargets.Empty, CheckInMetrics.Default);

    private static PhaseContent WithFirstRow(PhaseContent c, Func<SessionExerciseContent, SessionExerciseContent> change) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [change(c.Sessions[0].Exercises[0]), .. c.Sessions[0].Exercises.Skip(1)] }, .. c.Sessions.Skip(1)],
        };

    // @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-019: đổi liều + đổi tên phase → đúng hai dòng (ví dụ của spec)
    [Fact]
    public void ADR006_Lists_dose_and_name_changes()
    {
        var before = Base();
        var after = WithFirstRow(before with { Name = "Phase 2 — giảm tải" }, e => e with { Dose = e.Dose with { Sets = 4 } });

        Assert.Equal(new[] { "Đổi tên phase", "Machine shoulder press: 3 → 4 set" }, PhaseContentDiff.Describe(before, after));
    }

    // @ADR-f06b-phien-ban-giao-an-006: reps, RIR, nghỉ, ghi chú, thêm / bỏ bài
    [Fact]
    public void ADR006_Lists_exercise_changes()
    {
        var before = Base();
        var facePull = new SessionExerciseContent(Guid.NewGuid(), Guid.NewGuid(), FacePull, PlanDose.Default, null);
        var after = WithFirstRow(before, e => e with { Dose = new PlanDose(3, "10-12", "2", 90), Note = "Chậm" });
        after = after with { Sessions = [after.Sessions[0] with { Exercises = [.. after.Sessions[0].Exercises, facePull] }] };
        var withoutFacePull = after with { Sessions = [after.Sessions[0] with { Exercises = [after.Sessions[0].Exercises[0]] }] };

        Assert.Equal(
            new[]
            {
                "Machine shoulder press: reps 8–10 → 10–12", "Machine shoulder press: RIR 1–2 → 2", "Machine shoulder press: nghỉ 120 → 90 giây",
                "Machine shoulder press: đổi ghi chú", "Thêm bài Face pull vào Push",
            },
            PhaseContentDiff.Describe(before, after));
        Assert.Equal(new[] { "Bỏ bài Face pull khỏi Push" }, PhaseContentDiff.Describe(after, withoutFacePull));
    }

    // @ADR-f06b-phien-ban-giao-an-006: thực đơn — thêm bữa + món, đổi lượng, bỏ món
    [Fact]
    public void ADR006_Lists_menu_changes()
    {
        var before = Base();
        var lunch = new MealContent(Guid.NewGuid(), "Bữa trưa", new TimeOnly(12, 0), null, null,
            [new MealItemContent(Guid.NewGuid(), Guid.NewGuid(), UcGa, 150m, null)]);
        var withLunch = before with { Meals = [lunch] };
        var more = withLunch with { Meals = [lunch with { Items = [lunch.Items[0] with { Quantity = 200m }] }] };
        var empty = withLunch with { Meals = [lunch with { Items = [] }] };

        Assert.Equal(new[] { "Thực đơn: thêm bữa Bữa trưa", "Thực đơn: thêm Ức gà 150 g" }, PhaseContentDiff.Describe(before, withLunch));
        Assert.Equal(new[] { "Thực đơn: Ức gà 150 → 200 g" }, PhaseContentDiff.Describe(withLunch, more));
        Assert.Equal(new[] { "Thực đơn: bỏ Ức gà" }, PhaseContentDiff.Describe(withLunch, empty));
    }

    // @ADR-f06b-phien-ban-giao-an-006: ghi chú lịch tuần, số buổi, bổ sung, chỉ tiêu, check-in
    [Fact]
    public void ADR006_Lists_targets_check_in_and_other_changes()
    {
        var before = Base();
        var after = before with
        {
            ScheduleNote = "Tuần 3 nghỉ vai",
            SessionsPerWeek = 5,
            Supplements = [new SupplementContent("Whey", null, SupplementGroup.PostWorkout, null)],
            Targets = ActivityTargets.Empty with { Steps = new ActivityTarget(TargetKind.Exact, 10000m, null) },
            CheckInMetrics = CheckInMetrics.Default | CheckInMetric.Waist,
        };

        Assert.Equal(
            new[]
            {
                "Đổi ghi chú lịch tuần", "Số buổi mỗi tuần: 4 → 5", "Đổi thực phẩm bổ sung", "Chỉ tiêu bước: chưa đặt → 10.000",
                "Check-in: thêm vòng eo",
            },
            PhaseContentDiff.Describe(before, after));
    }

    // BUG-08 @BR-f05b-thuc-don-chi-tieu-036: dòng đổi chỉ tiêu ghi đơn vị như ô chỉ tiêu của coach — ngủ "giờ", nước "lít", muối "gram";
    // bước không đơn vị ("10.000–12.000"); số thập phân dấu phẩy
    [Fact]
    public void BR036_Target_changes_carry_units()
    {
        var before = Base() with { Targets = ActivityTargets.Empty with { Sleep = new ActivityTarget(TargetKind.Exact, 7m, null) } };
        var after = before with
        {
            Targets = new ActivityTargets(
                new ActivityTarget(TargetKind.Range, 10000m, 12000m), new ActivityTarget(TargetKind.AtLeast, 7.5m, null),
                new ActivityTarget(TargetKind.Exact, 3m, null), new ActivityTarget(TargetKind.Range, 2.5m, 5m), null),
        };

        Assert.Equal(
            new[]
            {
                "Chỉ tiêu bước: chưa đặt → 10.000–12.000", "Chỉ tiêu ngủ: 7 giờ → từ 7,5 giờ", "Chỉ tiêu nước: chưa đặt → 3 lít",
                "Chỉ tiêu muối: chưa đặt → 2,5–5 gram",
            },
            PhaseContentDiff.Describe(before, after));
    }

    // @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-019: đổi thứ tự buổi / bữa / món đi kèm thay đổi khác vẫn có dòng riêng
    [Fact]
    public void ADR006_Lists_reordered_sessions_meals_and_items_alongside_other_changes()
    {
        var pull = new SessionContent(Guid.NewGuid(), "Pull", SessionType.Pull, null, 60, null, 1, []);
        var com = new FoodSnapshot("Cơm", FoodGroup.Carb, FoodUnit.Gram, null);
        var lunch = new MealContent(Guid.NewGuid(), "Bữa trưa", new TimeOnly(12, 0), null, null,
            [new MealItemContent(Guid.NewGuid(), Guid.NewGuid(), UcGa, 150m, null), new MealItemContent(Guid.NewGuid(), Guid.NewGuid(), com, 100m, null)]);
        var dinner = new MealContent(Guid.NewGuid(), "Bữa tối", new TimeOnly(19, 0), null, null, []);
        var before = Base() with { Sessions = [Base().Sessions[0], pull], Meals = [lunch, dinner] };
        var after = before with
        {
            Name = "Phase 2 — giảm tải",
            Sessions = [before.Sessions[1], before.Sessions[0]],
            Meals = [dinner, lunch with { Items = [lunch.Items[1], lunch.Items[0]] }],
        };

        Assert.Equal(
            new[] { "Đổi tên phase", "Đổi thứ tự buổi", "Thực đơn: Bữa trưa đổi thứ tự món", "Thực đơn: đổi thứ tự bữa" },
            PhaseContentDiff.Describe(before, after));
    }

    // @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-026: không đổi gì (kể cả khác Id) → rỗng; chốt gốc → một dòng;
    // khác nhau mà không có câu riêng (chỉ lineage) → dòng chung
    [Fact]
    public void ADR006_Same_content_has_no_line_and_unknown_changes_get_a_generic_line()
    {
        var before = Base();
        var reIded = before with { Sessions = [before.Sessions[0] with { Id = Guid.NewGuid() }] };
        var original = new OriginalMealContent(Guid.NewGuid(), "Bữa trưa", null, null, []);
        var meal = new MealContent(Guid.NewGuid(), "Bữa trưa", null, null, null, []);
        var unlinked = before with { Meals = [meal], OriginalMeals = [original] };
        var linked = unlinked with { Meals = [meal with { OriginalMealId = original.Id }] };

        Assert.Empty(PhaseContentDiff.Describe(before, reIded));
        Assert.Equal(new[] { "Chốt lại thực đơn gốc" }, PhaseContentDiff.Describe(before, before with { OriginalMeals = [original] }));
        Assert.Equal(new[] { PhaseContentDiff.Other }, PhaseContentDiff.Describe(unlinked, linked));
    }
}
