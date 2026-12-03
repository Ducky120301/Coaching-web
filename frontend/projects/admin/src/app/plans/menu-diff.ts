import { MealItemModel, MealModel, MenuModel } from './plan.models';

/** Cờ khác gốc theo vị trí: `itemDiffers[i][k]` = món k của bữa i. `identical` = giống hệt bản gốc (tắt "Về thực đơn gốc"). */
export interface MenuDiffResult {
  mealDiffers: boolean[];
  itemDiffers: boolean[][];
  identical: boolean;
}

const same = (a: MealItemModel, b: MealItemModel): boolean => a.foodId === b.foodId && a.quantity === b.quantity;

// @BR-f05b-thuc-don-chi-tieu-027: bản chụp (đơn vị + số liệu) khác → chưa giống hệt; không ảnh hưởng cờ khác gốc (OQ-14/OQ-22)
const sameSnapshot = (a: MealItemModel, b: MealItemModel): boolean =>
  a.unit === b.unit &&
  (a.per === null || b.per === null
    ? a.per === b.per
    : a.per.kcal === b.per.kcal && a.per.carb === b.per.carb && a.per.fat === b.per.fat && a.per.protein === b.per.protein);

/**
 * @ADR-f05b-thuc-don-chi-tieu-007: cùng thuật toán với MenuComparison (C#) để tô hồng ngay khi sửa.
 * @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @BR-f05b-thuc-don-chi-tieu-026
 */
export function diffMenu(meals: MealModel[], original: MenuModel | null): MenuDiffResult {
  // @BR-f05b-thuc-don-chi-tieu-026: chưa có gốc → không đánh dấu
  if (!original || original.meals.length === 0) {
    return { mealDiffers: meals.map(() => false), itemDiffers: meals.map((m) => m.items.map(() => false)), identical: false };
  }

  const byId = new Map(original.meals.map((m) => [m.id, m] as const));
  const matched = new Set<string>();
  const mealDiffers: boolean[] = [];
  const itemDiffers: boolean[][] = [];

  for (const meal of meals) {
    const id = meal.originalMealId ?? undefined;
    const source = id !== undefined && !matched.has(id) ? byId.get(id) : undefined;
    if (!source) {
      // OQ-14: bữa không ghép được → mọi món là món thêm
      mealDiffers.push(false);
      itemDiffers.push(meal.items.map(() => true));
      continue;
    }
    matched.add(id!);

    const unclaimed = [...source.items];
    const flags = meal.items.map(() => false);
    const rest: number[] = [];
    // (1) món mang lineage nhận món gốc đó; khác thực phẩm/lượng → đánh dấu
    meal.items.forEach((it, k) => {
      const at = it.originalItemId ? unclaimed.findIndex((u) => u.id === it.originalItemId) : -1;
      if (at < 0) {
        rest.push(k);
        return;
      }
      const [claimed] = unclaimed.splice(at, 1);
      flags[k] = !same(it, claimed);
    });
    // (2) khớp món gốc chưa ai nhận theo (thực phẩm, lượng) → không đánh dấu; (3) còn lại = món thêm
    for (const k of rest) {
      const at = unclaimed.findIndex((u) => same(meal.items[k], u));
      if (at < 0) flags[k] = true;
      else unclaimed.splice(at, 1);
    }
    // (4) bữa còn món gốc chưa được nhận = có món bị bỏ
    mealDiffers.push(unclaimed.length > 0);
    itemDiffers.push(flags);
  }

  const flagged = mealDiffers.some(Boolean) || itemDiffers.some((row) => row.some(Boolean));
  return { mealDiffers, itemDiffers, identical: !flagged && sameContent(meals, original.meals) };
}

/** Giờ ăn chuẩn hoá như Meal.Time (C#): không có giờ bắt đầu → không có giờ ăn (bỏ giờ kết thúc lẻ). */
function timeOf(m: MealModel): string | null {
  return m.startTime ? `${m.startTime}–${m.endTime || ''}` : null;
}

// @BR-f05b-thuc-don-chi-tieu-027 / OQ-22: giống hệt = cùng bữa (thứ tự, tên, giờ ăn) và cùng món (thứ tự, thực phẩm, lượng, bản chụp)
function sameContent(meals: MealModel[], originals: MealModel[]): boolean {
  return (
    meals.length === originals.length &&
    meals.every((m, i) => {
      const o = originals[i];
      return (
        m.name === o.name &&
        timeOf(m) === timeOf(o) &&
        m.items.length === o.items.length &&
        m.items.every((it, k) => same(it, o.items[k]) && sameSnapshot(it, o.items[k]))
      );
    })
  );
}

/**
 * @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-006: "Về thực đơn gốc" — bản sao sâu của bản gốc, bỏ Id hiện tại, mang
 * lineage = Id của bản gốc để server chép bản chụp lúc chốt (nhánh b, ADR-f05b-thuc-don-chi-tieu-003).
 */
export function restoreOriginal(original: MenuModel): MealModel[] {
  return original.meals.map((m) => ({
    originalMealId: m.id ?? null,
    name: m.name,
    startTime: m.startTime,
    endTime: m.endTime,
    ...(m.totals ? { totals: { ...m.totals } } : {}),
    differsFromOriginal: false,
    items: m.items.map((i) => ({
      originalItemId: i.id ?? null,
      foodId: i.foodId,
      name: i.name,
      group: i.group,
      unit: i.unit,
      quantity: i.quantity,
      per: i.per ? { ...i.per } : null,
      ...(i.amounts ? { amounts: { ...i.amounts } } : {}),
      differsFromOriginal: false,
    })),
  }));
}
