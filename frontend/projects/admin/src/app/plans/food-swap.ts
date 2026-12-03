import { FoodGroupCode, FoodUnitCode, Macro } from './plan.models';

/**
 * @ADR-f05b-thuc-don-chi-tieu-005: đổi món tự tính lượng chỉ chạy ở trình soạn (như RIR↔RPE của F05a);
 * server chỉ nhận foodId + quantity và kiểm BR-008/011/012.
 */
export type MainMacro = 'protein' | 'carb' | 'fat' | null;

// @BR-f05b-thuc-don-chi-tieu-019: Đạm → Protein; Tinh bột, Trái cây, Rau → Carb; Chất béo → Fat; Khác → không có
const MAIN_MACRO: Record<FoodGroupCode, MainMacro> = {
  Protein: 'protein', Carb: 'carb', Fruit: 'carb', Vegetable: 'carb', Fat: 'fat', Other: null,
};

export function mainMacroOf(group: FoodGroupCode): MainMacro {
  return MAIN_MACRO[group];
}

export interface SwapFood {
  group: FoodGroupCode;
  unit: FoodUnitCode;
  /** Số liệu trong 100g (gram) / 1 đơn vị; null = không tính macro. */
  per: Macro | null;
}

const MIN_GRAM = 1;

/**
 * @BR-f05b-thuc-don-chi-tieu-020: cùng macro chính, cùng gram, hai bên macro chính > 0 → lượng mới = lượng cũ × macro cũ / macro mới.
 * @BR-f05b-thuc-don-chi-tieu-021: làm tròn tới 1 gram, phần lẻ ≥ 0,5 làm tròn lên.
 * @BR-f05b-thuc-don-chi-tieu-022: còn lại (khác macro chính, nhóm Khác, không tính macro, macro 0, khác đơn vị, làm tròn ra 0 gram) → null.
 * Không có mức tối đa (OQ-12, OQ-13).
 */
export function swapQuantity(from: SwapFood, quantity: number, to: SwapFood): number | null {
  const macro = mainMacroOf(from.group);
  if (macro === null || macro !== mainMacroOf(to.group)) return null;
  if (from.unit !== 'Gram' || to.unit !== 'Gram' || !from.per || !to.per) return null;
  const before = from.per[macro];
  const after = to.per[macro];
  if (!(before > 0) || !(after > 0) || !(quantity > 0)) return null;
  // toFixed(6) bỏ sai số dấu phẩy động (200 × 23,35 / 20 = 233,50000000000003) trước khi làm tròn nửa lên
  const exact = Number(((quantity * before) / after).toFixed(6));
  const rounded = Math.floor(exact + 0.5);
  return rounded >= MIN_GRAM ? rounded : null;
}
