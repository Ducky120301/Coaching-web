using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// Một món trong bữa (bảng PhaseMealItems). @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: giữ FoodId gốc + bản
/// chụp thực phẩm lúc thêm, không tham chiếu sống tới thư viện. @BR-f05b-thuc-don-chi-tieu-009: cùng thực phẩm được lặp, lượng riêng.
/// </summary>
public sealed class MealItem : Entity<Guid>
{
    /// <summary>@BR-f05b-thuc-don-chi-tieu-006: vị trí 1..n trong bữa.</summary>
    public int Position { get; private set; }

    public Guid FoodId { get; private set; }

    // @ADR-f05b-thuc-don-chi-tieu-003: bản chụp là 7 cột của chính dòng; ngoài entity chỉ thấy Snapshot
    private string Name { get; set; } = default!;

    private FoodGroup FoodGroup { get; set; }

    private FoodUnit Unit { get; set; }

    private decimal? Kcal { get; set; }

    private decimal? Carb { get; set; }

    private decimal? Fat { get; set; }

    private decimal? Protein { get; set; }

    public FoodSnapshot Snapshot => new(Name, FoodGroup, Unit,
        Kcal is { } kcal ? new FoodNutrition(kcal, Carb!.Value, Fat!.Value, Protein!.Value) : null);

    public FoodQuantity Quantity { get; private set; } = default!;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014 @BR-f05b-thuc-don-chi-tieu-015: số liệu của món, chưa làm tròn.</summary>
    public MacroAmounts Amounts => MacroAmounts.Of(Snapshot, Quantity.Value);

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-008: món gốc tương ứng (không FK); null = chưa ghép.</summary>
    public Guid? OriginalItemId { get; private set; }

    private MealItem() { }

    private MealItem(Guid id) : base(id) { }

    /// <summary>
    /// Kiểm một món gửi lên, chưa ghi gì (Phase kiểm hết mọi món rồi mới đổi). Thứ tự quyết bản chụp (ADR-f05b-thuc-don-chi-tieu-003):
    /// (a) Id là món của chính bữa đó, chưa món khác của lần lưu nhận → giữ Id; cùng FoodId thì giữ bản chụp, khác FoodId (đổi món)
    /// thì chụp lại theo (c) — chỉ thư viện, không lấy bản chụp món gốc; (b) dòng mới: <paramref name="originalSnapshot"/> = bản chụp
    /// món gốc (Phase tính từ lineage đã làm sạch, null = không có); (c) chụp từ thư viện — không có bản chụp thì từ chối.
    /// </summary>
    internal static Pending Check(MealItemDraft draft, IReadOnlyDictionary<Guid, MealItem> current, ISet<Guid> claimed,
        Func<Guid, FoodSnapshot?> snapshotFor, FoodSnapshot? originalSnapshot)
    {
        ArgumentNullException.ThrowIfNull(draft);

        // (a) @ADR-f05b-thuc-don-chi-tieu-003: đổi foodId giữ Id + lineage, chỉ chụp lại từ thư viện
        if (draft.Id is { } id && current.TryGetValue(id, out var existing) && claimed.Add(id))
        {
            var kept = existing.FoodId == draft.FoodId ? existing.Snapshot : FromLibrary(draft.FoodId, snapshotFor);
            return new Pending(existing, draft.FoodId, kept, FoodQuantity.Create(kept.Unit, draft.Quantity), draft.OriginalItemId);
        }

        // (b) @BR-f05b-thuc-don-chi-tieu-027 → (c)
        var snapshot = originalSnapshot ?? FromLibrary(draft.FoodId, snapshotFor);
        // @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012: lượng kiểm theo đơn vị của bản chụp
        return new Pending(null, draft.FoodId, snapshot, FoodQuantity.Create(snapshot.Unit, draft.Quantity), draft.OriginalItemId);
    }

    // @BR-f05b-thuc-don-chi-tieu-008: thực phẩm ẩn / không có / của coach khác → thư viện không trả bản chụp
    private static FoodSnapshot FromLibrary(Guid foodId, Func<Guid, FoodSnapshot?> snapshotFor) =>
        snapshotFor(foodId) ?? throw new DomainException("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn.");

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-006: chốt gốc trỏ món hiện tại vào bản chép của chính nó.</summary>
    internal void LinkOriginal(Guid originalItemId) => OriginalItemId = originalItemId;

    private void SetSnapshot(FoodSnapshot snapshot)
    {
        Name = snapshot.Name;
        FoodGroup = snapshot.Group;
        Unit = snapshot.Unit;
        Kcal = snapshot.Nutrition?.Kcal;
        Carb = snapshot.Nutrition?.Carb;
        Fat = snapshot.Nutrition?.Fat;
        Protein = snapshot.Nutrition?.Protein;
    }

    /// <summary>Món đã kiểm hợp lệ, chờ ghi vào bữa.</summary>
    internal sealed record Pending(MealItem? Existing, Guid FoodId, FoodSnapshot Snapshot, FoodQuantity Quantity, Guid? OriginalItemId)
    {
        public MealItem Apply(int position)
        {
            var row = Existing ?? new MealItem(Guid.CreateVersion7());
            row.FoodId = FoodId;
            row.SetSnapshot(Snapshot);
            row.Quantity = Quantity;
            row.OriginalItemId = OriginalItemId;
            row.Position = position;
            return row;
        }
    }
}
