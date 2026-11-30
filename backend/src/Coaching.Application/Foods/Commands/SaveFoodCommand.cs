namespace Coaching.Application.Foods.Commands;

/// <summary>
/// Thân POST/PUT thực phẩm (thay toàn bộ nội dung). <paramref name="Group"/>/<paramref name="Unit"/>: mã enum, không phân biệt
/// hoa/thường (ADR-f04-thu-vien-thuc-pham-003). Kcal…Protein: đủ 4 hoặc trống cả 4 (ADR-f04-thu-vien-thuc-pham-004, nối ở Task 3).
/// <paramref name="Version"/> bắt buộc khi sửa, bị bỏ qua khi thêm.
/// </summary>
public sealed record SaveFoodCommand(
    string? Name,
    string? Group,
    string? Unit,
    decimal? Kcal,
    decimal? Carb,
    decimal? Fat,
    decimal? Protein,
    string? Version);
