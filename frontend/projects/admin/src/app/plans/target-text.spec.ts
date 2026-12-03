import { describe, expect, it } from 'vitest';
import { CHECKIN_METRICS, DEFAULT_CHECKIN_METRICS, TargetModel } from './plan.models';
import { formatTarget, parseTarget, TargetField } from './target-text';

const exact = (from: number): TargetModel => ({ kind: 'Exact', from, to: null });
const range = (from: number, to: number): TargetModel => ({ kind: 'Range', from, to });
const atLeast = (from: number): TargetModel => ({ kind: 'AtLeast', from, to: null });

// @BR-f05b-thuc-don-chi-tieu-035: ô trống = không đặt chỉ tiêu
describe('parseTarget — ô trống', () => {
  it.each<TargetField>(['steps', 'sleep', 'water', 'salt'])('%s: "" và khoảng trắng → null', (field) => {
    expect(parseTarget(field, '')).toEqual({ ok: true, value: null });
    expect(parseTarget(field, '   ')).toEqual({ ok: true, value: null });
  });
});

// @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-040
// @BR-f05b-thuc-don-chi-tieu-041 @ADR-f05b-thuc-don-chi-tieu-009: một số / khoảng từ–đến / chỉ có "từ" (không có mức trần); bước dùng "." phân cách nghìn
describe('parseTarget — hợp lệ', () => {
  it.each<[TargetField, string, TargetModel]>([
    ['steps', '8000', exact(8000)],
    ['steps', '10.000', exact(10000)],
    ['steps', '10.000 bước', exact(10000)],
    ['steps', '10.000–12.000', range(10000, 12000)],
    ['steps', '10000-12000', range(10000, 12000)], // gạch nối thường giữa hai số cũng là khoảng (viết lại thành "–")
    ['steps', 'Từ 10.000', atLeast(10000)],
    ['steps', '150.000', exact(150000)], // BR-041: không có mức trần
    ['sleep', 'Từ 7 giờ', atLeast(7)],
    ['sleep', 'từ 7,5 giờ', atLeast(7.5)],
    ['sleep', '8–8 giờ', range(8, 8)],
    ['sleep', '30 giờ', exact(30)], // BR-041
    ['water', '3 lít', exact(3)],
    ['water', '2,5 lít', exact(2.5)],
    ['water', '2–3 lít', range(2, 3)],
    ['salt', '0 gram', exact(0)],
    ['salt', 'Từ 5 gram', atLeast(5)],
    ['salt', '60,5', exact(60.5)], // BR-041
    ['water', '21 lít', exact(21)], // BR-041
  ])('%s "%s"', (field, text, value) => {
    expect(parseTarget(field, text)).toEqual({ ok: true, value });
  });
});

// Ví dụ LOẠI của spec — câu báo nguyên văn như server (tech-design "Lỗi mới của PUT")
describe('parseTarget — bị từ chối', () => {
  it.each<[TargetField, string, string]>([
    ['steps', 'đến 12.000', 'Chỉ tiêu bước: nhập giá trị "từ".'], // BR-036
    ['steps', '–12.000', 'Chỉ tiêu bước: nhập giá trị "từ".'], // BR-036
    ['salt', 'khoảng 5 gram', 'Chỉ tiêu muối không hợp lệ.'], // BR-036: không phải một số / khoảng / "từ"
    ['sleep', '7 lít', 'Chỉ tiêu ngủ không hợp lệ.'], // sai đơn vị
    ['steps', '1.0000', 'Chỉ tiêu bước không hợp lệ.'], // nhóm nghìn sai
    ['water', '-1 lít', 'Chỉ tiêu nước không được âm.'], // BR-037
    ['steps', '12.000–10.000', 'Chỉ tiêu bước: "từ" đang lớn hơn "đến".'], // BR-038
    ['steps', '8.000,5', 'Chỉ tiêu bước là số nguyên.'], // BR-039
    ['salt', '2,25 gram', 'Chỉ tiêu muối tối đa 1 chữ số thập phân.'], // BR-040
    ['water', '100000000 lít', 'Chỉ tiêu nước không hợp lệ.'], // vượt khả năng lưu của cột — không phải mức trần (BR-041)
  ])('%s "%s" → %s', (field, text, error) => {
    expect(parseTarget(field, text)).toEqual({ ok: false, error });
  });
});

// @ADR-f05b-thuc-don-chi-tieu-009: viết lại đúng mẫu prototype ("10.000–12.000", "Từ 7 giờ"), số thập phân dấu phẩy
describe('formatTarget', () => {
  it.each<[TargetField, TargetModel | null, string]>([
    ['steps', null, ''],
    ['steps', exact(8000), '8.000'],
    ['steps', range(10000, 12000), '10.000–12.000'],
    ['steps', atLeast(10000), 'Từ 10.000'],
    ['sleep', atLeast(7), 'Từ 7 giờ'],
    ['sleep', atLeast(7.5), 'Từ 7,5 giờ'],
    ['water', exact(3), '3 lít'],
    ['water', range(2, 3), '2–3 lít'],
    ['salt', exact(0), '0 gram'],
  ])('%s %j → "%s"', (field, target, text) => {
    expect(formatTarget(field, target)).toBe(text);
  });

  it('round-trips: parseTarget(formatTarget(x)) = x', () => {
    const samples: [TargetField, TargetModel][] = [
      ['steps', exact(8000)], ['steps', range(10000, 12000)], ['steps', atLeast(100000)],
      ['sleep', range(7, 8.5)], ['water', atLeast(2.5)], ['salt', exact(50)],
    ];
    for (const [field, target] of samples) {
      expect(parseTarget(field, formatTarget(field, target))).toEqual({ ok: true, value: target });
    }
  });
});

// @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-046: 5 nhãn đúng thứ tự prototype; mặc định 4 chỉ số, không có Vòng eo
describe('CHECKIN_METRICS', () => {
  it('lists the five metrics in prototype order and defaults to all but Vòng eo', () => {
    expect(CHECKIN_METRICS.map((m) => m.label)).toEqual(['Cân nặng', 'Bước', 'Ngủ', 'Tuân thủ tập và ăn', 'Vòng eo (mỗi tuần)']);
    expect(DEFAULT_CHECKIN_METRICS.map((m) => m.code)).toEqual(['Weight', 'Steps', 'Sleep', 'Adherence']);
  });
});
