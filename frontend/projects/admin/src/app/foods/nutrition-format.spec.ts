import { describe, expect, it } from 'vitest';
import { formatNutrition, formatNutritionInput, parseNutrition } from './nutrition-format';

// @BR-f04-thu-vien-thuc-pham-006 @BR-f04-thu-vien-thuc-pham-007: hiển thị 1 chữ số thập phân, dấu phẩy; không tính macro → "—"
describe('formatNutrition', () => {
  it.each([
    [120, '120,0'],
    [0, '0,0'],
    [2.6, '2,6'],
    [21.13, '21,1'],
    [0.27, '0,3'],
    [2.65, '2,7'],
    [0.05, '0,1'],
    [654, '654,0'],
  ])('shows %s as "%s"', (value, text) => {
    expect(formatNutrition(value)).toBe(text);
  });

  it('shows — when the food has no nutrition', () => {
    expect(formatNutrition(null)).toBe('—');
  });
});

describe('formatNutritionInput', () => {
  it.each([
    [22.5, '22,5'],
    [21.13, '21,13'],
    [120, '120'],
    [0, '0'],
    [null, ''],
  ])('puts %s in the box as "%s"', (value, text) => {
    expect(formatNutritionInput(value)).toBe(text);
  });
});

// @BR-f04-thu-vien-thuc-pham-006: số ≥ 0, tối đa 2 chữ số thập phân, nhận dấu phẩy hoặc chấm; giá trị tối đa không chặn
describe('parseNutrition', () => {
  it.each([
    ['120', 120],
    ['0', 0],
    ['2,6', 2.6],
    ['2.6', 2.6],
    [' 22,5 ', 22.5],
    ['21,13', 21.13],
    ['12345678', 12345678],
    ['', null],
    ['   ', null],
  ])('reads "%s"', (text, expected) => {
    expect(parseNutrition(text)).toBe(expected);
  });

  it.each(['abc', '2,6 g', '1.2.3', ',5', '5,', '- abc'])('rejects "%s" as not a number', (text) => {
    expect(parseNutrition(text)).toBe('invalid');
  });

  it.each(['-1', '-0,5', '-23,456'])('rejects "%s" as negative', (text) => {
    expect(parseNutrition(text)).toBe('negative');
  });

  it.each(['23,456', '0.125'])('rejects "%s" for more than 2 decimal places', (text) => {
    expect(parseNutrition(text)).toBe('precision');
  });
});
