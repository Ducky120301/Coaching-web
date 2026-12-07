using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence.Configurations;

namespace Coaching.Api.IntegrationTests.Infrastructure;

/// <summary>@ADR-f06b-phien-ban-giao-an-001: bản chụp nội dung phiên bản lưu JSON — đọc lại y hệt, và bản cũ thiếu / thừa trường vẫn đọc được.</summary>
public sealed class PhaseVersionContentJsonTests
{
    private static PhaseContent Full() => new(
        "Phase 2", "Recomp", "Nghỉ Thứ 4", 4,
        [
            new SessionContent(Guid.NewGuid(), "Push", SessionType.Push, "Ngực + Vai", 60, "Khởi động kỹ", 0,
                [new SessionExerciseContent(Guid.NewGuid(), Guid.NewGuid(), new ExerciseSnapshot("Machine shoulder press", "Vai", "Machine", null),
                    new PlanDose(3, "8-10", "1-2", 120), "Chậm")]),
        ],
        [
            new MealContent(Guid.NewGuid(), "Bữa trưa", new TimeOnly(12, 0), new TimeOnly(13, 30), null,
                [new MealItemContent(Guid.NewGuid(), Guid.NewGuid(),
                    new FoodSnapshot("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 23m)), 150.5m, null)]),
        ],
        [],
        [new SupplementContent("Whey", "1 scoop", SupplementGroup.PreWorkout, "Sau tập")],
        new ActivityTargets(new ActivityTarget(TargetKind.Range, 8000m, 10000m), new ActivityTarget(TargetKind.AtLeast, 7.5m, null), null, null, "Giảm 0,3 kg/tuần"),
        CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Waist);

    [Fact]
    public void ADR001_Content_round_trips_through_the_database_json()
    {
        var content = Full();

        var read = PhaseVersionConfiguration.FromJson<PhaseContent>(PhaseVersionConfiguration.ToJson(content));

        Assert.True(content.SameAs(read));
        Assert.Equal(
            (150.5m, new TimeOnly(13, 30), CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Waist, 7.5m),
            (read.Meals[0].Items[0].Quantity, read.Meals[0].EndTime, read.CheckInMetrics, read.Targets.Sleep!.From));
    }

    [Fact]
    public void ADR001_Old_json_missing_and_extra_fields_still_reads()
    {
        const string old = """{"name":"Phase 1","goal":null,"scheduleNote":null,"sessionsPerWeek":3,"checkInMetrics":"Weight, Steps","laterField":42}""";

        var read = PhaseVersionConfiguration.FromJson<PhaseContent>(old);

        Assert.Equal(("Phase 1", 3, CheckInMetric.Weight | CheckInMetric.Steps), (read.Name, read.SessionsPerWeek, read.CheckInMetrics));
        Assert.Equal((0, 0, 0, 0), (read.Sessions.Count, read.Meals.Count, read.OriginalMeals.Count, read.Supplements.Count));
        Assert.Equal(ActivityTargets.Empty, read.Targets);
    }
}
