using Coaching.Application.Common;

namespace Coaching.Application.Foods;

/// <summary>Lỗi của thư viện thực phẩm (mã + câu chữ theo bảng API Contracts của tech-design F04).</summary>
public static class FoodErrors
{
    public static readonly Error NotFound =
        new("food.not_found", "Không tìm thấy thực phẩm.", ErrorKind.NotFound);

    // @BR-f04-thu-vien-thuc-pham-002: thực phẩm trùng đang ẩn → kèm Id để web admin gợi ý "Bỏ ẩn thực phẩm đó"
    public static Error Duplicate(Guid? hiddenFoodId) =>
        new("food.duplicate", "Đã có thực phẩm cùng tên.", ErrorKind.Conflict,
            hiddenFoodId is { } id ? new Dictionary<string, object?> { ["hiddenFoodId"] = id } : null);

    // @BR-f04-thu-vien-thuc-pham-014
    public static readonly Error VersionRequired =
        new("food.version_required", "Thiếu phiên bản thực phẩm. Tải lại thực phẩm rồi thử lại.");

    // @BR-f04-thu-vien-thuc-pham-014
    public static readonly Error VersionConflict =
        new("food.version_conflict", "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.", ErrorKind.Conflict);

    // @BR-f04-thu-vien-thuc-pham-003
    public static readonly Error GroupRequired = new("food.group_required", "Chọn nhóm thực phẩm.");

    // @BR-f04-thu-vien-thuc-pham-004
    public static readonly Error UnitRequired = new("food.unit_required", "Chọn đơn vị tính.");

    // @BR-f04-thu-vien-thuc-pham-003 @ADR-f04-thu-vien-thuc-pham-003: mã nhóm ngoài 6 nhóm (API Contracts: request.invalid)
    public static readonly Error GroupInvalid = new("request.invalid", "Nhóm thực phẩm không hợp lệ.");

    // @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: mã đơn vị ngoài 5 đơn vị (API Contracts: request.invalid)
    public static readonly Error UnitInvalid = new("request.invalid", "Đơn vị tính không hợp lệ.");

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005
    public static readonly Error InUse =
        new("food.in_use", "Thực phẩm đang có trong thực đơn, chỉ ẩn được.", ErrorKind.Conflict);
}
