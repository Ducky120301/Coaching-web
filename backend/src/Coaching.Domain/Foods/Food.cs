using Coaching.Domain.Common;

namespace Coaching.Domain.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-001: một thực phẩm trong thư viện của coach. Duy nhất theo (CoachId, NameKey) — kể cả thực phẩm
/// đang ẩn và bất kể đơn vị tính (chỉ mục duy nhất trong DB).
/// @BR-f04-thu-vien-thuc-pham-013: thực đơn (F05) lưu bản chụp số liệu lúc thêm món — sửa ở đây chỉ đổi bản trong thư viện.
/// </summary>
public sealed class Food : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int KeyMaxLength = 200;

    public Guid CoachId { get; private set; }

    public string Name { get; private set; } = default!;

    /// <summary>@ADR-f04-thu-vien-thuc-pham-002: khoá so trùng (LibraryNameKey) — chỉ aggregate ghi.</summary>
    public string NameKey { get; private set; } = default!;

    /// <summary>@ADR-f04-thu-vien-thuc-pham-002: khoá tìm kiếm, cùng chuẩn hoá với NameKey.</summary>
    public string SearchKey { get; private set; } = default!;

    public FoodGroup Group { get; private set; }

    public FoodUnit Unit { get; private set; }

    // @ADR-f04-thu-vien-thuc-pham-004: 4 cột decimal(9,2) NULL (cả 4 cùng null = không tính macro); ngoài aggregate chỉ thấy Nutrition
    private decimal? Kcal { get; set; }

    private decimal? Carb { get; set; }

    private decimal? Fat { get; set; }

    private decimal? Protein { get; set; }

    /// <summary>@ADR-f04-thu-vien-thuc-pham-004: null = thực phẩm không tính macro (BR-f04-thu-vien-thuc-pham-007).</summary>
    public FoodNutrition? Nutrition =>
        Kcal is { } kcal ? new FoodNutrition(kcal, Carb!.Value, Fat!.Value, Protein!.Value) : null;

    public bool IsHidden { get; private set; }

    /// <summary>@BR-f04-thu-vien-thuc-pham-014: rowversion do SQL Server sinh, dùng chặn ghi đè.</summary>
    public byte[] Version { get; private set; } = [];

    private Food() { }

    private Food(Guid id) : base(id) { }

    public static Food Create(Guid coachId, string? name, FoodGroup group, FoodUnit unit)
    {
        if (coachId == Guid.Empty)
            throw new DomainException("food.coach_required", "Thực phẩm phải thuộc một coach.");

        var food = new Food(Guid.CreateVersion7()) { CoachId = coachId };
        food.Rename(name);
        food.Classify(group, unit);
        return food;
    }

    // @BR-f04-thu-vien-thuc-pham-001: bắt buộc, ≤ 100 ký tự sau trim
    // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-002: khoá trùng/tìm kiếm luôn đi theo tên
    public void Rename(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new DomainException("food.name_required", "Nhập tên thực phẩm.");
        if (trimmed.Length > NameMaxLength)
            throw new DomainException("food.name_too_long", $"Tên thực phẩm tối đa {NameMaxLength} ký tự.");

        Name = trimmed;
        NameKey = LibraryNameKey.For(trimmed);
        SearchKey = NameKey;
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: đúng một nhóm trong 6,
    // đúng một đơn vị trong 5 (mã sai từ API bị chặn trước ở Application → 400 request.invalid)
    public void Classify(FoodGroup group, FoodUnit unit)
    {
        if (!Enum.IsDefined(group))
            throw new DomainException("food.group_invalid", "Nhóm thực phẩm không hợp lệ.");
        if (!Enum.IsDefined(unit))
            throw new DomainException("food.unit_invalid", "Đơn vị tính không hợp lệ.");

        Group = group;
        Unit = unit;
    }

    // @ADR-f04-thu-vien-thuc-pham-004: số liệu đã kiểm bởi FoodNutrition.Create (BR-f04-thu-vien-thuc-pham-006, 007, 012);
    // null = không tính macro (cả 4 cột null)
    public void SetNutrition(FoodNutrition? nutrition)
    {
        Kcal = nutrition?.Kcal;
        Carb = nutrition?.Carb;
        Fat = nutrition?.Fat;
        Protein = nutrition?.Protein;
    }

    // @BR-f04-thu-vien-thuc-pham-008: coach ẩn/bỏ ẩn được bất kỳ thực phẩm nào của mình; lặp lại không lỗi
    public void Hide() => IsHidden = true;

    // @BR-f04-thu-vien-thuc-pham-008
    public void Unhide() => IsHidden = false;
}
