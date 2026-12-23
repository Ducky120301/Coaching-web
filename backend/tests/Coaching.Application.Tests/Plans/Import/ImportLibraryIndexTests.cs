using Coaching.Application.Plans.Import;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportLibraryIndexTests
{
    private readonly ImportTestLibrary _library = new(Guid.NewGuid());

    // @BR-f15-import-giao-an-claude-012 @ADR-f15-import-giao-an-claude-005: bỏ tiền tố thứ tự, không phân biệt hoa thường, trùng dụng cụ
    [Theory]
    [InlineData("A. Rack Pull")]
    [InlineData("C1. Rack Pull")]
    [InlineData("rack pull")]
    [InlineData("Rack Pull")]
    public async Task BR012_Exercise_matches_by_name_without_order_prefix_and_same_equipment(string fileName)
    {
        var rack = _library.AddExercise("Rack Pull", "Barbell");

        var match = (await _library.IndexAsync()).MatchExercise(fileName, "barbell");

        Assert.Equal(rack.Id, match.Item!.Id);
        Assert.Null(match.Reason);
    }

    // @BR-f15-import-giao-an-claude-012: không phân biệt dấu
    [Fact]
    public async Task BR012_Vietnamese_name_matches_without_accents()
    {
        var press = _library.AddExercise("Đẩy ngực máy", "Máy");

        var match = (await _library.IndexAsync()).MatchExercise("B. day nguc may", "may");

        Assert.Equal(press.Id, match.Item!.Id);
    }

    // @BR-f15-import-giao-an-claude-012: khác dụng cụ / đang ẩn / gần giống → chưa khớp, không đoán
    [Fact]
    public async Task BR012_Other_equipment_hidden_or_near_name_does_not_match()
    {
        _library.AddExercise("Rack Pull", "Dumbbell");
        _library.AddExercise("Romanian Deadlift", "Barbell", hidden: true);
        var index = await _library.IndexAsync();

        var otherEquipment = index.MatchExercise("A. Rack Pull", "Barbell");
        var hidden = index.MatchExercise("A. Romanian Deadlift", "Barbell");
        var near = index.MatchExercise("A. Rack Pulls", "Dumbbell");

        Assert.Equal<(Guid?, string?)>((null, UnmatchedReasons.Equipment), (otherEquipment.Item?.Id, otherEquipment.Reason));
        Assert.Equal<(Guid?, string?, string?)>((null, UnmatchedReasons.Hidden, "Romanian Deadlift"),
            (hidden.Item?.Id, hidden.Reason, hidden.HiddenItem?.Name));
        Assert.Equal<(Guid?, string?)>((null, UnmatchedReasons.Missing), (near.Item?.Id, near.Reason));
    }

    // @BR-f15-import-giao-an-claude-013
    [Fact]
    public async Task BR013_Food_matches_by_name_case_and_accent_insensitive()
    {
        var rice = _library.AddFood("Cơm trắng");

        var match = (await _library.IndexAsync()).MatchFood("com TRANG");

        Assert.Equal((rice.Id, FoodUnit.Gram), (match.Item!.Id, match.Item.Unit));
    }

    // @BR-f15-import-giao-an-claude-013
    [Fact]
    public async Task BR013_Hidden_or_missing_food_does_not_match()
    {
        _library.AddFood("Cơm trắng", hidden: true);
        _library.AddFood("Ức gà (cân sống)");
        var index = await _library.IndexAsync();

        Assert.Equal(UnmatchedReasons.Hidden, index.MatchFood("Cơm trắng").Reason);
        Assert.Equal("Cơm trắng", index.MatchFood("Cơm trắng").HiddenItem!.Name);
        Assert.Equal(UnmatchedReasons.Missing, index.MatchFood("Ức gà đã nấu chín").Reason);
    }

    // @ADR-f15-import-giao-an-claude-005: chỉ mục đang hiện dùng được theo Id; tên vẫn đọc được để báo; liều mặc định thư viện giữ lại
    [Fact]
    public async Task ADR005_Only_visible_items_are_available_by_id()
    {
        var hidden = _library.AddExercise("Leg Press", "Machine", hidden: true);
        var dip = _library.AddExercise("Chest Dip", "Bodyweight", dose: ExerciseDose.Create(null, null, null, 1, 2, null));
        var rice = _library.AddFood("Cơm trắng", hidden: true);
        var index = await _library.IndexAsync();

        Assert.Null(index.VisibleExercise(hidden.Id));
        Assert.Equal("Leg Press", index.ExerciseName(hidden.Id));
        Assert.Equal("1-2", index.VisibleExercise(dip.Id)!.DefaultDose.Rir);
        Assert.Null(index.VisibleFood(rice.Id));
        Assert.Equal("Cơm trắng", index.FoodName(rice.Id));
        Assert.Equal("rack pull|barbell", ImportLibraryIndex.ExerciseKey("A. Rack Pull", "Barbell"));
        Assert.Equal("com trang", ImportLibraryIndex.FoodKey("Cơm Trắng"));
    }
}
