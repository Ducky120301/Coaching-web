namespace Coaching.Domain.Foods;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: điều kiện danh sách thực phẩm.
/// <paramref name="NormalizedQuery"/> đã qua LibraryNameKey.For (rỗng = không lọc tên); <paramref name="Group"/> null = mọi nhóm;
/// <paramref name="Hidden"/> = true chỉ thực phẩm đã ẩn, false chỉ thực phẩm đang hiện.
/// </summary>
public sealed record FoodFilter(string NormalizedQuery, FoodGroup? Group, bool Hidden);
