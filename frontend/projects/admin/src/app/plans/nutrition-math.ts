import { formatNutrition } from '../foods/nutrition-format';
import { Macro, MealItemModel, MealModel } from './plan.models';

/** @ADR-f05b-thuc-don-chi-tieu-004: cùng công thức với MacroAmounts (C#) — khoá bằng cùng ví dụ spec ở hai bên. */
export const ZERO_MACRO: Macro = Object.freeze({ kcal: 0, carb: 0, fat: 0, protein: 0 });

function add(a: Macro, b: Macro): Macro {
  return { kcal: a.kcal + b.kcal, carb: a.carb + b.carb, fat: a.fat + b.fat, protein: a.protein + b.protein };
}

/**
 * @BR-f05b-thuc-don-chi-tieu-013: gram — số liệu 100g × lượng / 100. @BR-f05b-thuc-don-chi-tieu-014: đơn vị đếm — số liệu 1 đơn vị × lượng.
 * @BR-f05b-thuc-don-chi-tieu-015: không tính macro (per null) hoặc chưa có lượng → 0. Không làm tròn.
 */
export function itemAmounts(item: Pick<MealItemModel, 'unit' | 'per' | 'quantity'>): Macro {
  const { per, quantity } = item;
  if (per === null || quantity === null) return { ...ZERO_MACRO };
  const of = (n: number) => (item.unit === 'Gram' ? (n * quantity) / 100 : n * quantity);
  return { kcal: of(per.kcal), carb: of(per.carb), fat: of(per.fat), protein: of(per.protein) };
}

/** @BR-f05b-thuc-don-chi-tieu-016: tổng bữa luôn tính lại từ các món. */
export function mealTotals(meal: MealModel): Macro {
  return meal.items.reduce((total, item) => add(total, itemAmounts(item)), { ...ZERO_MACRO });
}

/** @BR-f05b-thuc-don-chi-tieu-017: tổng ngày = mọi món của mọi bữa. */
export function dayTotals(meals: MealModel[]): Macro {
  return meals.reduce((total, meal) => add(total, mealTotals(meal)), { ...ZERO_MACRO });
}

/**
 * @BR-f05b-thuc-don-chi-tieu-018: 1 chữ số thập phân (nửa lên), dấu phẩy, luôn có ",0": 46 → "46,0", 0.12 → "0,1"; nhóm hàng nghìn
 * bằng dấu chấm như prototype (toLocaleString('vi-VN')): 2204.3 → "2.204,3".
 */
export function formatMacro(n: number): string {
  const [whole, decimal] = formatNutrition(n).split(',');
  return `${whole.replace(/\B(?=(\d{3})+(?!\d))/g, '.')},${decimal}`;
}
