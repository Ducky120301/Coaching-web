using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseMenuTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", Start, 4, 4, null, null));

    private static MealDraft Meal(string? name, string? start = null, string? end = null, Guid? id = null) =>
        new(id, null, name, start is null ? null : TimeOnly.Parse(start), end is null ? null : TimeOnly.Parse(end), []);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static string[] Names(Phase phase) => phase.Meals.Select(m => m.Name).ToArray();

    /// <summary>Thư viện rỗng — test bữa không có món nên không cần bản chụp.</summary>
    private static FoodSnapshot? NoLibrary(Guid foodId) => null;

    // @BR-f05b-thuc-don-chi-tieu-001: một thực đơn duy nhất trên phase, không gắn ngày — phase mới chưa có bữa
    [Fact]
    public void BR001_New_phase_has_one_empty_menu()
    {
        Assert.Empty(NewPhase().Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-002: tên bỏ khoảng trắng đầu/cuối, tối đa 100 ký tự
    [Fact]
    public void BR002_Meal_name_is_trimmed_and_100_characters_are_allowed()
    {
        var phase = NewPhase();
        var hundred = new string('a', 100);

        phase.ReplaceMenu([Meal("  Wake Up Meal  "), Meal(hundred)], NoLibrary);

        Assert.Equal(new[] { "Wake Up Meal", hundred }, Names(phase));
    }

    // @BR-f05b-thuc-don-chi-tieu-002
    [Theory]
    [InlineData(null, "meal.name_required")]
    [InlineData("", "meal.name_required")]
    [InlineData("   ", "meal.name_required")]
    public void BR002_Meal_without_name_is_rejected(string? name, string code)
    {
        Assert.Equal(code, ErrorOf(() => NewPhase().ReplaceMenu([Meal(name)], NoLibrary)));
    }

    // @BR-f05b-thuc-don-chi-tieu-002
    [Fact]
    public void BR002_Meal_name_longer_than_100_is_rejected_with_the_message()
    {
        var error = Assert.Throws<DomainException>(() => NewPhase().ReplaceMenu([Meal(new string('a', 101))], NoLibrary));

        Assert.Equal(("meal.name_too_long", "Tên bữa tối đa 100 ký tự."), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-003: giờ ăn không bắt buộc; có cả hai, không có, hoặc chỉ có giờ bắt đầu (OQ-08)
    [Fact]
    public void BR003_Meal_with_both_times_none_or_start_only_is_saved()
    {
        var phase = NewPhase();

        phase.ReplaceMenu([Meal("Bữa sáng", "07:00", "08:00"), Meal("Wake Up Meal"), Meal("Bữa phụ", "15:00", null)], NoLibrary);

        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), phase.Meals[0].Time);
        Assert.Null(phase.Meals[1].Time);
        Assert.Equal(new MealTime(new TimeOnly(15, 0), null), phase.Meals[2].Time);
    }

    // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ kết thúc thì không lưu (OQ-08)
    [Fact]
    public void BR003_Meal_with_end_time_only_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() => NewPhase().ReplaceMenu([Meal("Bữa sáng", null, "08:00")], NoLibrary));

        Assert.Equal(("meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu."),
            (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-004: bắt đầu trùng kết thúc được; bắt đầu sau kết thúc thì không
    [Fact]
    public void BR004_Start_equal_to_end_is_saved_and_start_after_end_is_rejected()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa trưa", "12:00", "12:00")], NoLibrary);
        Assert.Equal(new MealTime(new TimeOnly(12, 0), new TimeOnly(12, 0)), Assert.Single(phase.Meals).Time);

        var error = Assert.Throws<DomainException>(() => phase.ReplaceMenu([Meal("Bữa sáng", "08:00", "07:00")], NoLibrary));
        Assert.Equal(("meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc."), (error.Code, error.Message));
        Assert.Equal("Bữa trưa", Assert.Single(phase.Meals).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-005: thứ tự danh sách gửi lên là Position 1..n; gửi lại Id hiện có thì giữ bữa (Id) và đổi chỗ
    [Fact]
    public void BR005_Order_sent_is_kept_and_existing_meals_keep_their_ids()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa sáng"), Meal("Bữa trưa"), Meal("Bữa phụ")], NoLibrary);
        var ids = phase.Meals.ToDictionary(m => m.Name, m => m.Id);

        phase.ReplaceMenu([
            Meal("Bữa sáng", id: ids["Bữa sáng"]), Meal("Bữa phụ", id: ids["Bữa phụ"]), Meal("Bữa trưa", id: ids["Bữa trưa"]),
        ], NoLibrary);

        Assert.Equal(new[] { "Bữa sáng", "Bữa phụ", "Bữa trưa" }, Names(phase));
        Assert.Equal(new[] { 1, 2, 3 }, phase.Meals.Select(m => m.Position));
        Assert.Equal(ids["Bữa phụ"], phase.Meals[1].Id);
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: thay trọn — bữa vắng mặt bị bỏ, Id lạ là bữa mới, cùng Id gửi hai lần thì lần sau là bữa mới
    [Fact]
    public void ADR002_Replace_drops_missing_meals_and_treats_unknown_or_repeated_ids_as_new()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa sáng"), Meal("Bữa tối")], NoLibrary);
        var breakfast = phase.Meals[0].Id;

        phase.ReplaceMenu([Meal("Bữa sáng", id: breakfast), Meal("Bữa phụ", id: breakfast), Meal("Bữa khuya", id: Guid.NewGuid())], NoLibrary);

        Assert.Equal(new[] { "Bữa sáng", "Bữa phụ", "Bữa khuya" }, Names(phase));
        Assert.Equal(breakfast, phase.Meals[0].Id);
        Assert.Equal(3, phase.Meals.Select(m => m.Id).Distinct().Count());
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: kiểm hết rồi mới ghi — lỗi ở bữa thứ 3 thì thực đơn giữ nguyên
    [Fact]
    public void ADR002_Error_in_any_meal_leaves_the_menu_unchanged()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa sáng")], NoLibrary);

        Assert.Equal("meal.time_reversed",
            ErrorOf(() => phase.ReplaceMenu([Meal("Bữa trưa"), Meal("Bữa phụ"), Meal("Bữa tối", "20:00", "19:00")], NoLibrary)));

        Assert.Equal(new[] { "Bữa sáng" }, Names(phase));
        Assert.Equal(1, phase.Meals[0].Position);
    }

    // @BR-f05b-thuc-don-chi-tieu-007: nháp lưu được với thực đơn trống
    [Fact]
    public void BR007_Empty_menu_is_allowed()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa tối")], NoLibrary);

        phase.ReplaceMenu([], NoLibrary);

        Assert.Empty(phase.Meals);
    }
}
