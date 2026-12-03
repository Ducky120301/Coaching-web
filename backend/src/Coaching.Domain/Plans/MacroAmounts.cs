using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-004: kcal/Carb/Fat/Protein của món, bữa hoặc ngày — luôn tính từ bản chụp + lượng, không lưu, không làm
/// tròn (@BR-f05b-thuc-don-chi-tieu-018: làm tròn chỉ khi trình bày).
/// </summary>
public sealed record MacroAmounts(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    public static readonly MacroAmounts Zero = new(0m, 0m, 0m, 0m);

    // @BR-f05b-thuc-don-chi-tieu-016 @BR-f05b-thuc-don-chi-tieu-017: tổng cộng từ số chưa làm tròn
    public MacroAmounts Add(MacroAmounts other) =>
        new(Kcal + other.Kcal, Carb + other.Carb, Fat + other.Fat, Protein + other.Protein);

    public static MacroAmounts Of(FoodSnapshot snapshot, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        // @BR-f05b-thuc-don-chi-tieu-015: không tính macro → góp 0
        if (snapshot.Nutrition is not { } n)
            return Zero;

        // @BR-f05b-thuc-don-chi-tieu-013: gram — số liệu trong 100g × lượng / 100
        // @BR-f05b-thuc-don-chi-tieu-014: quả/scoop/muỗng/thìa — số liệu 1 đơn vị × lượng
        return snapshot.Unit == FoodUnit.Gram
            ? new(n.Kcal * quantity / 100m, n.Carb * quantity / 100m, n.Fat * quantity / 100m, n.Protein * quantity / 100m)
            : new(n.Kcal * quantity, n.Carb * quantity, n.Fat * quantity, n.Protein * quantity);
    }

    public static MacroAmounts Sum(IEnumerable<MacroAmounts> amounts) => amounts.Aggregate(Zero, (total, a) => total.Add(a));
}
