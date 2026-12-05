using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseContentWriterTests
{
    private readonly Guid _coachId = Guid.NewGuid();
    private readonly FakeExerciseRepository _exercises = new();
    private readonly FakeCategoryRepository _categories = new();
    private readonly FakeFoodRepository _foods = new();

    private PhaseContentWriter Writer() => new(_exercises, _categories, _foods);

    private (Exercise Exercise, Food Food) Library()
    {
        var muscle = ExerciseCategory.Create(_coachId, CategoryKind.MuscleGroup, "Vai", 1);
        var equipment = ExerciseCategory.Create(_coachId, CategoryKind.Equipment, "Machine", 1);
        _categories.Categories.AddRange([muscle, equipment]);
        var exercise = Exercise.Create(_coachId, "Machine shoulder press", muscle.Id, equipment.Id);
        _exercises.Exercises.Add(exercise);
        var food = Food.Create(_coachId, "Ức gà", FoodGroup.Protein, FoodUnit.Gram);
        _foods.Foods.Add(food);
        return (exercise, food);
    }

    private static SavePhaseCommand Command(Phase p) =>
        new(p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, null, "AQ==");

    // @ADR-f06b-phien-ban-giao-an-005: writer áp đủ mọi phần của thân "Lưu phase" (thông tin, buổi + bài chụp thư viện, thực đơn chụp thực
    // phẩm, bổ sung, chỉ tiêu, check-in) lên phase được truyền vào — cùng kết quả như Lưu nháp F05
    [Fact]
    public async Task ADR005_Writer_applies_every_part_of_the_save_body()
    {
        var (exercise, food) = Library();
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 2", new DateOnly(2026, 11, 10), 4, 4, null, null));
        var command = Command(phase) with
        {
            Name = "Phase 2 — giảm tải",
            Sessions = [new SessionDraft(null, "Push", "PUSH", null, null, null, 0,
                [new SessionExerciseDraft(null, exercise.Id, 4, null, null, null, null, null)])],
            Meals = [new MealCommand(null, null, "Bữa trưa", "12:00", "13:00", [new MealItemCommand(null, null, food.Id, 150m)])],
            Supplements = [new SupplementCommand("Whey", "1 scoop", "PostWorkout", null)],
            Targets = new TargetsCommand(new TargetCommand("Exact", 10000m, null), null, null, null, null),
            CheckInMetrics = ["Weight", "Waist"],
        };

        var result = await Writer().ApplyAsync(phase, command, _coachId);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("Phase 2 — giảm tải", phase.Name);
        var row = Assert.Single(Assert.Single(phase.Sessions).Exercises);
        Assert.Equal(("Machine shoulder press", "Vai", 4), (row.Snapshot.Name, row.Snapshot.MuscleGroup, row.Dose.Sets));
        var item = Assert.Single(Assert.Single(phase.Meals).Items);
        Assert.Equal(("Ức gà", 150m), (item.Snapshot.Name, item.Quantity.Value));
        Assert.Equal("Whey", Assert.Single(phase.Supplements).Name);
        Assert.Equal(new ActivityTarget(TargetKind.Exact, 10000m, null), phase.Targets.Steps);
        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Waist, phase.CheckInMetrics);
    }

    // @ADR-f06b-phien-ban-giao-an-005: thân hỏng (bữa null) → 400 phase.menu_invalid TRƯỚC khi đổi gì (thông tin giữ nguyên)
    [Fact]
    public async Task ADR005_Broken_menu_body_is_rejected_before_anything_changes()
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 2", new DateOnly(2026, 11, 10), 4, 4, null, null));

        var result = await Writer().ApplyAsync(phase, Command(phase) with { Name = "Đổi tên", Meals = [null] }, _coachId);

        Assert.Equal(PhaseErrors.MenuInvalid, result.Error);
        Assert.Equal("Phase 2", phase.Name);
    }

    // @ADR-f06b-phien-ban-giao-an-005: buổi null → 400 phase.sessions_invalid
    [Fact]
    public async Task ADR005_Null_session_is_rejected()
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 2", new DateOnly(2026, 11, 10), 4, 4, null, null));

        var result = await Writer().ApplyAsync(phase, Command(phase) with { Sessions = [null!] }, _coachId);

        Assert.Equal(PhaseErrors.SessionsInvalid, result.Error);
    }
}
