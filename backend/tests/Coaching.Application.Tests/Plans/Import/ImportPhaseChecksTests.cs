using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportPhaseChecksTests
{
    private static readonly IReadOnlyList<string?> Days = ["p1_s1", null, null, null, null, null, null];
    private static readonly IReadOnlyDictionary<string, string?> Names = new Dictionary<string, string?> { ["p1_s1"] = "Pull" };

    private static SavePhaseCommand Valid() => new("Phase 2: Accumulation 2", new DateOnly(2026, 11, 10), 4, 5, "Recomposition", null,
        [new SessionDraft(null, "Pull", "PULL", null, null, null, 0, [new SessionExerciseDraft(null, Guid.NewGuid(), 3, "8-10", "2", null, 120, null)])],
        null, Supplements: [new SupplementCommand("Creatine", "5 gram", "PreWorkout", null)]);

    // @BR-f15-import-giao-an-claude-031
    [Fact]
    public void BR031_Valid_phase_has_no_violation() => Assert.Empty(ImportPhaseChecks.Check(0, Valid(), Days, Names));

    // @BR-f15-import-giao-an-claude-031 @ADR-f15-import-giao-an-claude-007: báo đủ mọi vi phạm, không dừng ở lỗi đầu
    [Fact]
    public void BR031_Every_violation_is_reported_not_only_the_first()
    {
        var command = Valid() with
        {
            Name = new string('P', 120),
            Weeks = 60,
            SessionsPerWeek = 8,
            Goal = new string('g', 201),
            Sessions = [new SessionDraft(null, new string('s', 101), null, new string('m', 201), null, null, 0,
                [new SessionExerciseDraft(null, Guid.NewGuid(), 3, "8-10", "2", null, 120, new string('n', 501))])],
            Supplements = [new SupplementCommand("", new string('d', 101), "PreWorkout", null)],
        };

        var found = ImportPhaseChecks.Check(1, command, Days, Names).Select(v => (v.Phase, v.Code)).ToList();

        Assert.Equal(new[]
        {
            (1, "phase.name_too_long"), (1, "phase.weeks_out_of_range"), (1, "phase.sessions_per_week_out_of_range"),
            (1, "phase.goal_too_long"), (1, "session.name_too_long"), (1, "session.muscle_groups_too_long"), (1, "plan.note_too_long"),
            (1, "supplement.name_required"), (1, "supplement.dose_too_long"),
        }, found);
    }

    // @ADR-f15-import-giao-an-claude-007: câu báo dùng chính hằng số giới hạn của domain
    [Fact]
    public void ADR007_Messages_use_the_domain_limits()
    {
        var violation = Assert.Single(ImportPhaseChecks.Check(0, Valid() with { Name = new string('P', 120) }, Days, Names));

        Assert.Equal(("name", $"Tên phase tối đa {Phase.NameMaxLength} ký tự."), (violation.Field, violation.Message));
    }

    // @BR-f15-import-giao-an-claude-031: lịch tuần xếp một buổi vào hai thứ — mỗi buổi chỉ một thứ
    [Fact]
    public void BR031_Session_scheduled_on_two_days_is_a_violation()
    {
        IReadOnlyList<string?> days = ["p1_s1", null, null, "p1_s1", null, null, null];

        var violation = Assert.Single(ImportPhaseChecks.Check(0, Valid(), days, Names));

        Assert.Equal(("schedule", "session.weekday_duplicate", "Buổi \"Pull\" được xếp vào nhiều thứ; mỗi buổi chỉ xếp vào một thứ."),
            (violation.Field, violation.Code, violation.Message));
    }

    // @BR-f15-import-giao-an-claude-031: tên buổi trống
    [Fact]
    public void BR031_Empty_session_name_is_a_violation()
    {
        var command = Valid() with { Sessions = [new SessionDraft(null, " ", null, null, null, null, 0, [])] };

        var violation = Assert.Single(ImportPhaseChecks.Check(0, command, Days, Names));

        Assert.Equal(("sessions[0].name", "session.name_required"), (violation.Field, violation.Code));
    }

    // @BR-f15-import-giao-an-claude-031: tên bữa trống
    [Fact]
    public void BR031_Empty_meal_name_is_a_violation()
    {
        var command = Valid() with { Meals = [new MealCommand(null, null, "", "07:00", null, [])] };

        var violation = Assert.Single(ImportPhaseChecks.Check(0, command, Days, Names));

        Assert.Equal(("meals[0].name", "meal.name_required"), (violation.Field, violation.Code));
    }

    // @BR-f15-import-giao-an-claude-031: bữa có giờ kết thúc mà thiếu giờ bắt đầu
    [Fact]
    public void BR031_Meal_with_end_time_but_no_start_time_is_a_violation()
    {
        var command = Valid() with { Meals = [new MealCommand(null, null, "Bữa sáng", null, "08:00", [])] };

        var violation = Assert.Single(ImportPhaseChecks.Check(0, command, Days, Names));

        Assert.Equal(("meals[0].startTime", "meal.time_incomplete"), (violation.Field, violation.Code));
    }
    // @BR-f15-import-giao-an-claude-031: giờ bắt đầu sau giờ kết thúc (22:00–01:00) → vi phạm ở xem trước, không để Domain chặn lúc tạo
    [Fact]
    public void BR031_Meal_starting_after_it_ends_is_a_violation()
    {
        var command = Valid() with { Meals = [new MealCommand(null, null, "Bữa khuya", "22:00", "01:00", [])] };

        var violation = Assert.Single(ImportPhaseChecks.Check(0, command, Days, Names));

        Assert.Equal(("meals[0].startTime", "meal.time_reversed"), (violation.Field, violation.Code));
    }

    // @BR-f15-import-giao-an-claude-031: tên bữa dài quá Meal.NameMaxLength
    [Fact]
    public void BR031_Meal_name_over_the_limit_is_a_violation()
    {
        var command = Valid() with { Meals = [new MealCommand(null, null, new string('b', Meal.NameMaxLength + 1), null, null, [])] };

        var violation = Assert.Single(ImportPhaseChecks.Check(0, command, Days, Names));

        Assert.Equal(("meals[0].name", "meal.name_too_long"), (violation.Field, violation.Code));
    }
}
