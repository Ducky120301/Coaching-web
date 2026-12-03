import { describe, expect, it } from 'vitest';
import { diffMenu, restoreOriginal } from './menu-diff';
import { MealItemModel, MealModel, MenuModel } from './plan.models';

const ZERO = { kcal: 0, carb: 0, fat: 0, protein: 0 };
const UC_GA = { kcal: 120, carb: 0, fat: 2.6, protein: 22.5 };

function item(id: string, foodId: string, quantity: number | null, originalItemId: string | null = null): MealItemModel {
  return { id, originalItemId, foodId, name: foodId, group: 'Protein', unit: 'Gram', quantity, per: foodId === 'uc-ga' ? UC_GA : null };
}

function meal(id: string, name: string, items: MealItemModel[], originalMealId: string | null = null): MealModel {
  return { id, originalMealId, name, startTime: null, endTime: null, items };
}

// Bản gốc: Bữa sáng (Hạnh nhân 20) · Bữa trưa (Ức gà 200, Cơm trắng 250) — cùng ví dụ MenuComparisonTests
const ORIGINAL: MenuModel = {
  meals: [
    { ...meal('ob', 'Bữa sáng', [item('oi1', 'hanh-nhan', 20)]), startTime: '07:00', endTime: '08:00' },
    meal('ol', 'Bữa trưa', [item('oi2', 'uc-ga', 200), item('oi3', 'com-trang', 250)]),
  ],
  totals: ZERO,
};

/** Thực đơn ngay sau khi chốt: Id riêng, lineage trỏ bản gốc. */
function pinned(): MealModel[] {
  return [
    { ...meal('b', 'Bữa sáng', [item('i1', 'hanh-nhan', 20, 'oi1')], 'ob'), startTime: '07:00', endTime: '08:00' },
    meal('l', 'Bữa trưa', [item('i2', 'uc-ga', 200, 'oi2'), item('i3', 'com-trang', 250, 'oi3')], 'ol'),
  ];
}

// @BR-f05b-thuc-don-chi-tieu-026: chưa có gốc → không cờ, identical false
describe('diffMenu — chưa có thực đơn gốc', () => {
  it('marks nothing and is never identical', () => {
    const meals = pinned();
    meals[1].items[0].foodId = 'ca-trang';
    expect(diffMenu(meals, null)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: false });
  });
});

// @ADR-f05b-thuc-don-chi-tieu-007: cùng bộ ví dụ với MenuComparisonTests (C#)
describe('diffMenu — đã có thực đơn gốc', () => {
  // @BR-f05b-thuc-don-chi-tieu-023
  it('marks nothing right after pin and is identical', () => {
    expect(diffMenu(pinned(), ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: true });
  });

  // @BR-f05b-thuc-don-chi-tieu-024
  it('marks a swapped item and an added item, not the meal', () => {
    const meals = pinned();
    meals[1].items[0].foodId = 'ca-trang';
    meals[0].items.push(item('new', 'chuoi', 100));
    const diff = diffMenu(meals, ORIGINAL);
    expect(diff.itemDiffers).toEqual([[false, true], [true, false]]);
    expect(diff.mealDiffers).toEqual([false, false]);
    expect(diff.identical).toBe(false);
  });

  // @BR-f05b-thuc-don-chi-tieu-024
  it('marks an item whose quantity changed', () => {
    const meals = pinned();
    meals[1].items[1].quantity = 200;
    expect(diffMenu(meals, ORIGINAL).itemDiffers).toEqual([[false], [false, true]]);
  });

  // @BR-f05b-thuc-don-chi-tieu-024
  it('clears the mark when the item is swapped back like the original', () => {
    const meals = pinned();
    meals[1].items[0].foodId = 'ca-trang';
    meals[1].items[0].foodId = 'uc-ga';
    expect(diffMenu(meals, ORIGINAL).identical).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-025
  it('marks the meal of a dropped item', () => {
    const meals = pinned();
    meals[0].items = [];
    const diff = diffMenu(meals, ORIGINAL);
    expect(diff.mealDiffers).toEqual([true, false]);
    expect(diff.itemDiffers).toEqual([[], [false, false]]);
  });

  // @BR-f05b-thuc-don-chi-tieu-025: thêm lại Hạnh nhân 20 (không lineage) → nhận món gốc chưa ai nhận
  it('clears the meal mark when the dropped item is added back like the original', () => {
    const meals = pinned();
    meals[0].items = [item('again', 'hanh-nhan', 20)];
    expect(diffMenu(meals, ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: true });
  });

  // @BR-f05b-thuc-don-chi-tieu-027: thêm lại cùng thực phẩm + lượng nhưng bản chụp thư viện mới hơn → không đánh dấu (OQ-14/OQ-22) nhưng
  // không giống hệt → "Về thực đơn gốc" bật để lấy lại bản chụp lúc chốt (cùng ví dụ MenuComparisonTests)
  it('is not identical when an item added back like the original carries a newer snapshot', () => {
    const meals = pinned();
    meals[1].items = [{ ...item('again', 'uc-ga', 200), per: { ...UC_GA, protein: 25 } }, meals[1].items[1]];
    expect(diffMenu(meals, ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: false });
  });

  it('is not identical when an item snapshot unit differs', () => {
    const meals = pinned();
    meals[1].items[0] = { ...meals[1].items[0], unit: 'Piece' };
    expect(diffMenu(meals, ORIGINAL).identical).toBe(false);
  });

  // OQ-14
  it('marks every item of a meal added after pin', () => {
    const meals = [...pinned(), meal('k', 'Bữa khuya', [item('k1', 'chuoi', 100), item('k2', 'hanh-nhan', 10)])];
    const diff = diffMenu(meals, ORIGINAL);
    expect(diff.itemDiffers[2]).toEqual([true, true]);
    expect(diff.mealDiffers[2]).toBe(false);
  });

  // OQ-22 (a)
  it('has no mark but is not identical when a whole meal is dropped', () => {
    const diff = diffMenu(pinned().slice(1), ORIGINAL);
    expect(diff).toEqual({ mealDiffers: [false], itemDiffers: [[false, false]], identical: false });
  });

  it('is not identical when a meal is renamed or items are reordered', () => {
    const renamed = pinned();
    renamed[0].name = 'Ăn sáng';
    const reordered = pinned();
    reordered[1].items.reverse();
    expect(diffMenu(renamed, ORIGINAL).identical).toBe(false);
    expect(diffMenu(reordered, ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: false });
  });

  // như Meal.Time (C#): giờ kết thúc không có giờ bắt đầu = không có giờ ăn
  it('ignores an end time without a start time when comparing meal times', () => {
    const meals = pinned();
    meals[1].endTime = '13:00';
    expect(diffMenu(meals, ORIGINAL).identical).toBe(true);
  });

  it('treats an empty item quantity as changed', () => {
    const meals = pinned();
    meals[1].items[0].quantity = null;
    expect(diffMenu(meals, ORIGINAL).itemDiffers[1]).toEqual([true, false]);
  });
});

// @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-006
describe('restoreOriginal', () => {
  it('deep-copies the original with lineage to it and without current ids', () => {
    const restored = restoreOriginal(ORIGINAL);
    expect(restored.map((m) => [m.id, m.originalMealId, m.name, m.startTime, m.endTime])).toEqual([
      [undefined, 'ob', 'Bữa sáng', '07:00', '08:00'],
      [undefined, 'ol', 'Bữa trưa', null, null],
    ]);
    expect(restored[1].items.map((i) => [i.id, i.originalItemId, i.foodId, i.quantity])).toEqual([
      [undefined, 'oi2', 'uc-ga', 200],
      [undefined, 'oi3', 'com-trang', 250],
    ]);
    expect(restored[1].items[0].per).toEqual(UC_GA);
    restored[1].items[0].per!.protein = 23;
    restored[0].items.pop();
    expect(ORIGINAL.meals[1].items[0].per!.protein).toBe(22.5);
    expect(ORIGINAL.meals[0].items).toHaveLength(1);
    expect(diffMenu(restored, ORIGINAL).identical).toBe(false); // Bữa sáng vừa mất món
    expect(diffMenu(restoreOriginal(ORIGINAL), ORIGINAL).identical).toBe(true);
  });
});
