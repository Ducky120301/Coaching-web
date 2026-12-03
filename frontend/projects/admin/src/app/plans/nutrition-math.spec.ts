import { describe, expect, it } from 'vitest';
import { ZERO_MACRO, dayTotals, formatMacro, itemAmounts, mealTotals } from './nutrition-math';
import { Macro, MealItemModel, MealModel } from './plan.models';

const chicken: MealItemModel = {
  foodId: 'f-chicken', name: 'Ức gà', group: 'Protein', unit: 'Gram', quantity: 200, per: { kcal: 165, carb: 0, fat: 3.6, protein: 23 },
};
const rice: MealItemModel = {
  foodId: 'f-rice', name: 'Cơm trắng', group: 'Carb', unit: 'Gram', quantity: 250, per: { kcal: 130, carb: 28.2, fat: 0.3, protein: 2.7 },
};
const egg: MealItemModel = {
  foodId: 'f-egg', name: 'Trứng gà', group: 'Protein', unit: 'Piece', quantity: 2, per: { kcal: 72, carb: 0.4, fat: 4.8, protein: 6.3 },
};
const whey: MealItemModel = { foodId: 'f-whey', name: 'Whey', group: 'Protein', unit: 'Scoop', quantity: 1.5, per: { kcal: 92, carb: 0, fat: 0, protein: 23 } };
const salt: MealItemModel = { foodId: 'f-salt', name: 'Muối hồng', group: 'Other', unit: 'Gram', quantity: 2, per: null };
const oil: MealItemModel = { foodId: 'f-oil', name: 'Dầu', group: 'Fat', unit: 'Gram', quantity: 100, per: { kcal: 0.36, carb: 0, fat: 0.04, protein: 0 } };

const meal = (name: string, ...items: MealItemModel[]): MealModel => ({ name, startTime: null, endTime: null, items });

function expectMacro(actual: Macro, expected: Macro): void {
  for (const key of ['kcal', 'carb', 'fat', 'protein'] as const) expect(actual[key]).toBeCloseTo(expected[key], 9);
}

// @BR-f05b-thuc-don-chi-tieu-013: gram — số liệu 100g × lượng / 100
describe('itemAmounts — gram', () => {
  it('Ức gà 200 g, Protein 23 → 46 g Protein', () => {
    expectMacro(itemAmounts(chicken), { kcal: 330, carb: 0, fat: 7.2, protein: 46 });
  });

  it('Cơm trắng 250 g, 130 kcal → 325 kcal', () => {
    expect(itemAmounts(rice).kcal).toBeCloseTo(325, 9);
  });
});

// @BR-f05b-thuc-don-chi-tieu-014: đơn vị đếm — số liệu 1 đơn vị × lượng
describe('itemAmounts — đơn vị đếm', () => {
  it('Trứng gà 2 quả, Protein 6,3 → 12,6', () => {
    expect(itemAmounts(egg).protein).toBeCloseTo(12.6, 9);
  });

  it('Whey 1,5 scoop, 92 kcal → 138 kcal', () => {
    expect(itemAmounts(whey).kcal).toBeCloseTo(138, 9);
  });
});

// @BR-f05b-thuc-don-chi-tieu-015: không tính macro → 0; lượng chưa nhập → 0
describe('itemAmounts — góp 0', () => {
  it('Muối hồng không tính macro', () => {
    expect(itemAmounts(salt)).toEqual(ZERO_MACRO);
  });

  it('lượng chưa nhập', () => {
    expect(itemAmounts({ ...chicken, quantity: null })).toEqual(ZERO_MACRO);
  });

  it('không đổi tổng bữa 650 kcal', () => {
    expect(mealTotals(meal('Bữa trưa', { ...rice, quantity: 500 }, salt)).kcal).toBeCloseTo(650, 9);
  });
});

// @BR-f05b-thuc-don-chi-tieu-016 @BR-f05b-thuc-don-chi-tieu-017: tổng bữa / tổng ngày tính lại từ món
describe('mealTotals / dayTotals', () => {
  it('tổng bữa = tổng các món', () => {
    expectMacro(mealTotals(meal('Bữa sáng', egg, whey)), { kcal: 282, carb: 0.8, fat: 9.6, protein: 47.1 });
  });

  it('bỏ món thì tổng tính lại', () => {
    expectMacro(mealTotals(meal('Bữa sáng', egg)), { kcal: 144, carb: 0.8, fat: 9.6, protein: 12.6 });
  });

  it('tổng ngày = mọi món của mọi bữa; thực đơn trống → 0', () => {
    expectMacro(dayTotals([meal('Bữa sáng', egg, whey), meal('Bữa trưa', chicken, rice, salt)]),
      { kcal: 937, carb: 71.3, fat: 17.55, protein: 99.85 });
    expect(dayTotals([])).toEqual(ZERO_MACRO);
    expect(dayTotals([meal('Bữa tối')])).toEqual(ZERO_MACRO);
  });
});

// @BR-f05b-thuc-don-chi-tieu-018: cộng số chưa làm tròn, chỉ làm tròn 1 chữ số khi trình bày, dấu phẩy
describe('formatMacro', () => {
  it('3 món × 0,04 Fat: mỗi món "0,0", tổng bữa 0,12 → "0,1"', () => {
    const snack = meal('Bữa phụ', oil, oil, oil);
    expect(snack.items.map((i) => formatMacro(itemAmounts(i).fat))).toEqual(['0,0', '0,0', '0,0']);
    expect(formatMacro(mealTotals(snack).fat)).toBe('0,1');
  });

  it.each([
    [46, '46,0'],
    [12.6, '12,6'],
    [0.12, '0,1'],
    [0.04, '0,0'],
    [2.65, '2,7'],
    [937, '937,0'],
    // prototype: toLocaleString('vi-VN') nhóm hàng nghìn bằng dấu chấm
    [1071.75, '1.071,8'],
    [2204.3, '2.204,3'],
    [12345.65, '12.345,7'],
    [1000, '1.000,0'],
    [999.96, '1.000,0'],
  ])('%s → "%s"', (value, text) => {
    expect(formatMacro(value)).toBe(text);
  });
});
