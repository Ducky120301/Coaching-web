namespace Coaching.Application.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-005: điểm cắm "thực phẩm đang có trong thực đơn". F05 thay đăng ký bằng truy vấn thực đơn thật;
/// luồng xoá không phải sửa.
/// </summary>
public interface IFoodUsage
{
    Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default);
}

/// <summary>@ADR-f04-thu-vien-thuc-pham-005: P1 chưa có thực đơn → không thực phẩm nào đang được dùng.</summary>
public sealed class NoFoodUsage : IFoodUsage
{
    public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => Task.FromResult(false);
}
