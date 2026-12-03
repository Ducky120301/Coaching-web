namespace Coaching.Domain.Plans;

/// <summary>Kết quả so thực đơn với thực đơn gốc: Id bữa/món đánh dấu khác gốc; <see cref="Identical"/> = giống hệt bản gốc.</summary>
public sealed record MenuDiff(IReadOnlySet<Guid> DifferentMealIds, IReadOnlySet<Guid> DifferentItemIds, bool Identical)
{
    public static MenuDiff None { get; } = new(new HashSet<Guid>(), new HashSet<Guid>(), false);
}

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-007: đánh dấu khác gốc tính lúc đọc, không lưu. Cùng thuật toán với web (menu-diff.ts).
/// </summary>
public static class MenuComparison
{
    public static MenuDiff Compare(IReadOnlyList<Meal> meals, IReadOnlyList<OriginalMeal> originals)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(originals);

        // @BR-f05b-thuc-don-chi-tieu-026: chưa có thực đơn gốc → không đánh dấu gì
        if (originals.Count == 0)
            return MenuDiff.None;

        var byId = originals.ToDictionary(m => m.Id);
        var matched = new HashSet<Guid>();
        var differentMeals = new HashSet<Guid>();
        var differentItems = new HashSet<Guid>();

        foreach (var meal in meals)
        {
            var original = meal.OriginalMealId is { } id && byId.TryGetValue(id, out var found) && matched.Add(id) ? found : null;
            if (original is null)
            {
                // OQ-14 @BR-f05b-thuc-don-chi-tieu-024: bữa không ghép được với bữa gốc → mọi món là món thêm
                differentItems.UnionWith(meal.Items.Select(i => i.Id));
                continue;
            }

            var unclaimed = original.Items.ToList();
            var rest = new List<MealItem>();
            foreach (var item in meal.Items)
            {
                // (1) @BR-f05b-thuc-don-chi-tieu-024: món mang lineage nhận món gốc đó — đổi thực phẩm hoặc đổi lượng → đánh dấu
                var claimed = item.OriginalItemId is { } originalItemId
                    ? unclaimed.FirstOrDefault(u => u.Id == originalItemId)
                    : null;
                if (claimed is null)
                {
                    rest.Add(item);
                    continue;
                }
                unclaimed.Remove(claimed);
                if (!SameAs(item, claimed))
                    differentItems.Add(item.Id);
            }

            foreach (var item in rest)
            {
                // (2) @BR-f05b-thuc-don-chi-tieu-025: thêm lại như gốc (cùng thực phẩm + lượng) → nhận món gốc chưa ai nhận, không đánh dấu
                var twin = unclaimed.FirstOrDefault(u => SameAs(item, u));
                if (twin is null)
                    differentItems.Add(item.Id); // (3) món thêm
                else
                    unclaimed.Remove(twin);
            }

            // (4) @BR-f05b-thuc-don-chi-tieu-025: bữa còn món gốc chưa được nhận = có món bị bỏ
            if (unclaimed.Count > 0)
                differentMeals.Add(meal.Id);
        }

        // OQ-22 (a): xoá cả bữa không có cờ, nhưng thực đơn không còn giống gốc (nút "Về thực đơn gốc" vẫn bật)
        var identical = differentMeals.Count == 0 && differentItems.Count == 0 && SameContent(meals, originals);
        return new MenuDiff(differentMeals, differentItems, identical);
    }

    private static bool SameAs(MealItem item, OriginalMealItem original) =>
        item.FoodId == original.FoodId && item.Quantity.Value == original.Quantity.Value;

    // @BR-f05b-thuc-don-chi-tieu-027: bản chụp (đơn vị + số liệu) khác → chưa giống hệt; không đổi cờ khác gốc (OQ-14/OQ-22)
    private static bool SameSnapshot(MealItem item, OriginalMealItem original) =>
        item.Snapshot.Unit == original.Snapshot.Unit && item.Snapshot.Nutrition == original.Snapshot.Nutrition;

    // @BR-f05b-thuc-don-chi-tieu-027: giống hệt = cùng bữa (thứ tự, tên, giờ ăn) và cùng món (thứ tự, thực phẩm, lượng, bản chụp)
    private static bool SameContent(IReadOnlyList<Meal> meals, IReadOnlyList<OriginalMeal> originals)
    {
        var ordered = originals.OrderBy(m => m.Position).ToList();
        if (meals.Count != ordered.Count)
            return false;
        for (var i = 0; i < meals.Count; i++)
        {
            var (meal, original) = (meals[i], ordered[i]);
            var (items, originalItems) = (meal.Items, original.Items);
            if (meal.Name != original.Name || meal.Time != original.Time || items.Count != originalItems.Count)
                return false;
            for (var k = 0; k < items.Count; k++)
                if (!SameAs(items[k], originalItems[k]) || !SameSnapshot(items[k], originalItems[k]))
                    return false;
        }
        return true;
    }
}
