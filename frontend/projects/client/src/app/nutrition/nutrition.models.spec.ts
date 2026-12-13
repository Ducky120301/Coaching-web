import { describe, expect, it } from 'vitest';
import { BREAKFAST, NUTRITION } from './nutrition.fixtures';
import { leadText, macroBars, mealNote, mealTime, quantityText, supplementGroups } from './nutrition.models';

describe('nutrition.models', () => {
  // prototype HvDinhDuong: "Áp dụng từ 30/11 trong phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối."
  it('formats the lead line like the prototype', () => {
    expect(leadText(NUTRITION)).toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối.');
    expect(leadText({ ...NUTRITION, salt: null })).toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước.');
    expect(leadText({ ...NUTRITION, water: null, salt: null })).toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau.');
  });

  // prototype: thanh macro theo tỉ lệ năng lượng (P×4, C×4, F×9), "165,7 g"
  it('builds macro bars by energy share', () => {
    expect(macroBars(NUTRITION.totals!)).toEqual([
      { label: 'Protein', grams: '165,7 g', width: 30 },
      { label: 'Carb', grams: '262 g', width: 48 },
      { label: 'Fat', grams: '55 g', width: 22 },
    ]);
  });

  // prototype: "07:00–08:00", "80 gram", "2 quả"; ghi chú bữa "Khoảng 758 kcal, protein 51 g" / "Không tính vào macro trong ngày"
  it('formats meal time, quantities and notes', () => {
    expect(mealTime(BREAKFAST)).toBe('07:00–08:00');
    expect(mealTime({ ...BREAKFAST, endTime: null })).toBe('07:00');
    expect(mealTime(NUTRITION.meals[0])).toBe('');
    expect(BREAKFAST.items.map(quantityText)).toEqual(['80 gram', '2 quả', '1 thìa']);
    expect(quantityText({ name: 'x', quantity: 2.5, unit: 'Teaspoon', countsMacro: false })).toBe('2,5 thìa');
    expect(mealNote(BREAKFAST)).toBe('Khoảng 758 kcal, protein 51 g');
    expect(mealNote(NUTRITION.meals[0])).toBe('Không tính vào macro trong ngày');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-023: nhóm theo thứ tự Pre-workout, Post-workout, Vitamin, Vi chất; ngày dùng theo nhóm
  it('groups supplements with their days of use', () => {
    expect(supplementGroups(NUTRITION.supplements).map((g) => [g.title, g.days, g.items.map((i) => i.name)])).toEqual([
      ['Pre-workout', 'Chỉ ngày tập', ['Creatine']],
      ['Post-workout', 'Chỉ ngày tập', ['Glutamine']],
      ['Vitamin', 'Mỗi ngày', ['Vitamin C']],
    ]);
    expect(supplementGroups([])).toEqual([]);
  });
});
