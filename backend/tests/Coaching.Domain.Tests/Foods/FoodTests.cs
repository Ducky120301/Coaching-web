using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Tests.Foods;

public sealed class FoodTests
{
    private static readonly Guid CoachId = Guid.NewGuid();

    private static Food Create(string? name = "Cơm trắng", FoodGroup group = FoodGroup.Carb, FoodUnit unit = FoodUnit.Gram) =>
        Food.Create(CoachId, name, group, unit);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @ADR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-001: tên đã trim; NameKey/SearchKey theo LibraryNameKey;
    // thực phẩm mới chưa ẩn, chưa có số liệu
    [Fact]
    public void ADR001_Create_keeps_trimmed_name_group_unit_and_keys()
    {
        var food = Create("  Ức gà   (cân sống) ", FoodGroup.Protein, FoodUnit.Gram);

        Assert.NotEqual(Guid.Empty, food.Id);
        Assert.Equal(CoachId, food.CoachId);
        Assert.Equal("Ức gà   (cân sống)", food.Name);
        Assert.Equal("uc ga (can song)", food.NameKey);
        Assert.Equal(food.NameKey, food.SearchKey);
        Assert.Equal(FoodGroup.Protein, food.Group);
        Assert.Equal(FoodUnit.Gram, food.Unit);
        Assert.Null(food.Nutrition);
        Assert.False(food.IsHidden);
    }

    [Fact]
    public void ADR001_Food_belongs_to_a_coach() =>
        Assert.Equal("food.coach_required", ErrorOf(() => Food.Create(Guid.Empty, "Cơm trắng", FoodGroup.Carb, FoodUnit.Gram)));

    // @BR-f04-thu-vien-thuc-pham-001: tên trống hoặc chỉ có khoảng trắng → báo thiếu tên
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR001_Name_is_required(string? name) => Assert.Equal("food.name_required", ErrorOf(() => Create(name)));

    // @BR-f04-thu-vien-thuc-pham-001: đúng 100 ký tự sau trim lưu được; 101 → không lưu
    [Fact]
    public void BR001_Name_is_at_most_100_characters_after_trim()
    {
        Assert.Equal(100, Create($"  {new string('a', 100)}  ").Name.Length);
        Assert.Equal("food.name_too_long", ErrorOf(() => Create(new string('a', 101))));
    }

    // @BR-f04-thu-vien-thuc-pham-002: tên chỉ khác hoa/thường, dấu, khoảng trắng thừa, kiểu gạch → cùng khoá; bất kể đơn vị tính
    [Theory]
    [InlineData("Ức gà (cân sống)", "uc ga (CÂN  SỐNG)")]
    [InlineData("Cá ngừ – hộp", "ca ngu - hop")]
    [InlineData("Tôm", "tom")]
    public void BR002_Names_written_differently_share_the_name_key(string existing, string candidate) =>
        Assert.Equal(Create(existing, FoodGroup.Protein, FoodUnit.Gram).NameKey,
            Create(candidate, FoodGroup.Protein, FoodUnit.Scoop).NameKey);

    // @BR-f04-thu-vien-thuc-pham-002: tên khác nhau thật sự → khoá khác nhau
    [Fact]
    public void BR002_Different_names_have_different_keys() =>
        Assert.NotEqual(Create("Khoai lang luộc (cân chín)").NameKey, Create("Khoai lang (cân sống)").NameKey);

    // @BR-f04-thu-vien-thuc-pham-002: đổi tên → khoá trùng/tìm kiếm đi theo tên mới
    [Fact]
    public void BR002_Rename_updates_the_keys()
    {
        var food = Create("Cá tuyết", FoodGroup.Protein);

        food.Rename("Cá rô phi (cân sống)");

        Assert.Equal("Cá rô phi (cân sống)", food.Name);
        Assert.Equal("ca ro phi (can song)", food.NameKey);
        Assert.Equal(food.NameKey, food.SearchKey);
        Assert.Equal("food.name_required", ErrorOf(() => food.Rename(" ")));
        Assert.Equal("Cá rô phi (cân sống)", food.Name);
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: đúng một nhóm trong 6, một đơn vị trong 5
    [Fact]
    public void BR003_BR004_Classify_sets_one_group_and_one_unit()
    {
        var food = Create("Chuối (bỏ vỏ)", FoodGroup.Carb, FoodUnit.Gram);

        food.Classify(FoodGroup.Fruit, FoodUnit.Piece);

        Assert.Equal((FoodGroup.Fruit, FoodUnit.Piece), (food.Group, food.Unit));
        Assert.Equal(6, Enum.GetValues<FoodGroup>().Length);
        Assert.Equal(5, Enum.GetValues<FoodUnit>().Length);
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004: giá trị ngoài danh sách cố định → không lưu
    [Fact]
    public void BR003_BR004_Group_and_unit_outside_the_fixed_lists_are_rejected()
    {
        var food = Create();

        Assert.Equal("food.group_invalid", ErrorOf(() => food.Classify((FoodGroup)99, FoodUnit.Gram)));
        Assert.Equal("food.unit_invalid", ErrorOf(() => food.Classify(FoodGroup.Carb, (FoodUnit)99)));
        Assert.Equal((FoodGroup.Carb, FoodUnit.Gram), (food.Group, food.Unit));
    }

    // @BR-f04-thu-vien-thuc-pham-013: sửa thực phẩm chỉ đổi bản trong thư viện — thực phẩm khác (và bản chụp ở thực đơn F05) không đổi
    // Chốt tạm: bản chụp số liệu của thực đơn chỉ kiểm thật được khi F05 có thực đơn (scenario @manual của BR-013).
    [Fact]
    public void BR013_Editing_a_food_changes_only_that_food()
    {
        var chicken = Create("Ức gà (cân sống)", FoodGroup.Protein);
        var rice = Create("Cơm trắng", FoodGroup.Carb);

        chicken.Rename("Ức gà bỏ da (cân sống)");
        chicken.Classify(FoodGroup.Protein, FoodUnit.Piece);

        Assert.Equal(("Ức gà bỏ da (cân sống)", FoodUnit.Piece), (chicken.Name, chicken.Unit));
        Assert.Equal(("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram), (rice.Name, rice.Group, rice.Unit));
    }
}
