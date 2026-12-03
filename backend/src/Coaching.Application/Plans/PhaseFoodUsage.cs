using Coaching.Application.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm đang dùng = có ít nhất
/// một món trong thực đơn hoặc thực đơn gốc của phase bất kỳ (kể cả Nháp). Thay <see cref="NoFoodUsage"/> của F04.
/// </summary>
public sealed class PhaseFoodUsage(IPhaseRepository phases) : IFoodUsage
{
    public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => phases.UsesFoodAsync(foodId, ct);
}
