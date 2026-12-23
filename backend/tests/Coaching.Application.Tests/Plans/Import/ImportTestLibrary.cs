using Coaching.Application.Plans.Import;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

/// <summary>F15: thư viện bài tập + danh mục + thực phẩm giả của một coach (nhóm cơ "Ngực"; dụng cụ tạo khi cần).</summary>
internal sealed class ImportTestLibrary
{
    private readonly ExerciseCategory _muscle;

    public ImportTestLibrary(Guid coachId)
    {
        CoachId = coachId;
        _muscle = ExerciseCategory.Create(coachId, CategoryKind.MuscleGroup, "Ngực", 1);
        Categories.Categories.Add(_muscle);
    }

    public Guid CoachId { get; }

    public FakeExerciseRepository Exercises { get; } = new();

    public FakeCategoryRepository Categories { get; } = new();

    public FakeFoodRepository Foods { get; } = new();

    public Exercise AddExercise(string name, string equipment, bool hidden = false, ExerciseDose? dose = null, string? video = null)
    {
        var category = Categories.Categories.FirstOrDefault(c => c.Kind == CategoryKind.Equipment && c.Name == equipment)
            ?? AddEquipment(equipment);
        var exercise = Exercise.Create(CoachId, name, _muscle.Id, category.Id);
        if (dose is not null)
            exercise.SetDose(dose);
        if (video is not null)
            exercise.SetVideo(video);
        if (hidden)
            exercise.Hide();
        Exercises.Exercises.Add(exercise);
        return exercise;
    }

    public Food AddFood(string name, FoodUnit unit = FoodUnit.Gram, bool hidden = false, FoodNutrition? nutrition = null)
    {
        var food = Food.Create(CoachId, name, FoodGroup.Carb, unit);
        if (nutrition is not null)
            food.SetNutrition(nutrition);
        if (hidden)
            food.Hide();
        Foods.Foods.Add(food);
        return food;
    }

    /// <summary>Thêm mọi bài / thực phẩm của file (đơn vị theo lượng ghi trong file), trừ tên trong <paramref name="except"/> và tên đã có.</summary>
    public void AddAll(ClaudePlanHtml file, params string[] except)
    {
        foreach (var (name, equipment) in file.Exercises())
        {
            if (!except.Contains(name) && !Exercises.Exercises.Any(e => e.Name == name))
                AddExercise(name, equipment);
        }
        foreach (var (name, unit) in file.FoodsWithUnits())
        {
            if (!except.Contains(name) && !Foods.Foods.Any(f => f.Name == name))
                AddFood(name, Enum.Parse<FoodUnit>(unit));
        }
    }

    public Task<ImportLibraryIndex> IndexAsync() =>
        ImportLibraryIndex.LoadAsync(Exercises, Categories, Foods, CoachId, CancellationToken.None);

    private ExerciseCategory AddEquipment(string name)
    {
        var category = ExerciseCategory.Create(CoachId, CategoryKind.Equipment, name, Categories.Categories.Count + 1);
        Categories.Categories.Add(category);
        return category;
    }
}
