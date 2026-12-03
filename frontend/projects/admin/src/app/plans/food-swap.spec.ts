import { describe, expect, it } from 'vitest';
import { SwapFood, mainMacroOf, swapQuantity } from './food-swap';
import { Macro } from './plan.models';

const per = (kcal: number, carb: number, fat: number, protein: number): Macro => ({ kcal, carb, fat, protein });
const gram = (group: SwapFood['group'], p: Macro | null): SwapFood => ({ group, unit: 'Gram', per: p });

const UC_GA = gram('Protein', per(120, 0, 2.6, 23));
const CA_TRANG = gram('Protein', per(90, 0, 1, 20));
const COM_TRANG = gram('Carb', per(130, 28.7, 0.3, 2.7));
const KHOAI_LANG = gram('Carb', per(86, 20.1, 0.1, 1.6));
const CHUOI = gram('Fruit', per(89, 22.8, 0.3, 1.1));
const TAO = gram('Fruit', per(52, 13.8, 0.2, 0.3));
const DAU_O_LIU = gram('Fat', per(884, 0, 100, 0));
const BO = gram('Fat', per(160, 8.5, 14.7, 2));
const CAI_BO_XOI = gram('Vegetable', per(23, 0.3, 0.4, 2.9));
const BONG_CAI = gram('Vegetable', per(34, 7, 0.4, 2.8));
const MUOI_HONG = gram('Other', null);
const BOT_QUE = gram('Other', per(247, 80.6, 1.2, 4));
const TRUNG_GA: SwapFood = { group: 'Protein', unit: 'Piece', per: per(72, 0.4, 4.8, 6.3) };

describe('mainMacroOf — @BR-f05b-thuc-don-chi-tieu-019', () => {
  it.each([
    ['Protein', 'protein'], ['Carb', 'carb'], ['Fruit', 'carb'], ['Vegetable', 'carb'], ['Fat', 'fat'], ['Other', null],
  ] as const)('%s → %s', (group, macro) => {
    expect(mainMacroOf(group)).toBe(macro);
  });
});

describe('swapQuantity — @ADR-f05b-thuc-don-chi-tieu-005', () => {
  // @BR-f05b-thuc-don-chi-tieu-020
  it('Ức gà 200 gram (46g Protein) → Cá trắng (Protein 20) = 230 gram', () => {
    expect(swapQuantity(UC_GA, 200, CA_TRANG)).toBe(230);
  });

  // @BR-f05b-thuc-don-chi-tieu-019: Tinh bột ↔ Trái cây ↔ Rau cùng macro chính Carb
  it.each([
    ['Cơm trắng → Khoai lang', COM_TRANG, 250, KHOAI_LANG, 357], // 250 × 28,7 / 20,1 = 356,97
    ['Chuối → Táo', CHUOI, 120, TAO, 198], // 120 × 22,8 / 13,8 = 198,26
    ['Cơm trắng → Chuối', COM_TRANG, 100, CHUOI, 126], // 100 × 28,7 / 22,8 = 125,88
    ['Bông cải → Khoai lang', BONG_CAI, 300, KHOAI_LANG, 104], // 300 × 7 / 20,1 = 104,48
    ['Dầu ô liu → Bơ', DAU_O_LIU, 10, BO, 68], // 10 × 100 / 14,7 = 68,03
  ])('%s', (_name, from, quantity, to, expected) => {
    expect(swapQuantity(from, quantity, to)).toBe(expected);
  });

  // @BR-f05b-thuc-don-chi-tieu-021: làm tròn tới 1 gram, ≥ 0,5 làm tròn lên
  it.each([
    [23.35, 234], // 200 × 23,35 / 20 = 233,5 → 234
    [23.34, 233], // 233,4 → 233
  ])('Protein %s trong 100g → %s gram', (protein, expected) => {
    expect(swapQuantity(gram('Protein', per(120, 0, 2.6, protein)), 200, CA_TRANG)).toBe(expected);
  });

  // @BR-f05b-thuc-don-chi-tieu-022
  it.each([
    ['khác macro chính (Ức gà → Cơm trắng)', UC_GA, 200, COM_TRANG],
    ['đổi sang nhóm Khác (Muối hồng → Bột quế)', MUOI_HONG, 2, BOT_QUE],
    ['đổi giữa hai món nhóm Khác có số liệu', BOT_QUE, 5, BOT_QUE],
    ['món mới không tính macro', CA_TRANG, 200, gram('Protein', null)],
    ['món cũ không tính macro', gram('Protein', null), 200, CA_TRANG],
    ['món mới có macro chính 0', UC_GA, 200, gram('Protein', per(10, 1, 1, 0))],
    ['món cũ có macro chính 0', gram('Protein', per(10, 1, 1, 0)), 200, CA_TRANG],
    ['khác đơn vị (Ức gà gram → Trứng gà quả)', UC_GA, 200, TRUNG_GA],
    ['ra dưới 1 gram (Cải bó xôi 1 gram → Bông cải: 0,04)', CAI_BO_XOI, 1, BONG_CAI],
  ])('%s → null (coach nhập lượng)', (_name, from, quantity, to) => {
    expect(swapQuantity(from, quantity, to)).toBeNull();
  });

  // @BR-f05b-thuc-don-chi-tieu-020: lượng không có mức tối đa (OQ-12, OQ-13) — lượng lớn vẫn tự tính
  it('Bông cải 5000 gram → Cải bó xôi = 116667 gram (5000 × 7 / 0,3 = 116666,67)', () => {
    expect(swapQuantity(BONG_CAI, 5000, CAI_BO_XOI)).toBe(116667);
  });

  it('lượng cũ chưa nhập (0) → null', () => {
    expect(swapQuantity(UC_GA, 0, CA_TRANG)).toBeNull();
  });
});
