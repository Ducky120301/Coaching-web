import { TargetKindCode, TargetModel } from './plan.models';

/**
 * @ADR-f05b-thuc-don-chi-tieu-009: ô chữ chỉ tiêu của tab "Check-in và chỉ tiêu" ↔ dạng cấu trúc của API.
 * Đọc "8000", "10.000–12.000" (bước: "." phân cách nghìn), "Từ 7 giờ", "2,5 lít" (bỏ chữ đơn vị cuối); viết lại đúng mẫu đó.
 * Kiểm cùng luật, cùng câu báo với `TargetRule` của server (@BR-f05b-thuc-don-chi-tieu-036 … @BR-f05b-thuc-don-chi-tieu-041)
 * để báo lỗi ngay dưới ô; server vẫn là nơi kiểm cuối.
 */
export type TargetField = 'steps' | 'sleep' | 'water' | 'salt';

export type ParseResult = { ok: true; value: TargetModel | null } | { ok: false; error: string };

interface TargetRule {
  label: string;
  unit: string;
  decimals: number;
}

// @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040; @BR-f05b-thuc-don-chi-tieu-041: không có mức trần (OQ-16)
const RULES: Record<TargetField, TargetRule> = {
  steps: { label: 'bước', unit: 'bước', decimals: 0 },
  sleep: { label: 'ngủ', unit: 'giờ', decimals: 1 },
  water: { label: 'nước', unit: 'lít', decimals: 1 },
  salt: { label: 'muối', unit: 'gram', decimals: 1 },
};

/** Khả năng lưu của cột (= `TargetRule.StorageMax` của server) — giới hạn kỹ thuật, không phải mức trần nghiệp vụ. */
const STORAGE_MAX = 99_999_999.9;

const STEPS_NUMBER = /^-?(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d+)?$/;
const DECIMAL_NUMBER = /^-?\d+(?:,\d+)?$/;
const FROM_PREFIX = /^từ\s+/iu;
const TO_PREFIX = /^đến\s+/iu;
/** Khoảng: "–" hoặc "-" ngay sau một chữ số ("10.000–12.000", "10000-12000"); "-1" đứng đầu là dấu trừ, không phải khoảng. */
const RANGE = /^(.*?\d)\s*[–-]\s*(.+)$/u;

interface ReadNumber {
  value: number;
  fractionDigits: number;
}

function readNumber(field: TargetField, text: string): ReadNumber | null {
  const t = text.trim();
  if (!(field === 'steps' ? STEPS_NUMBER : DECIMAL_NUMBER).test(t)) return null;
  const [whole, fraction = ''] = t.replace(/\./g, '').split(',');
  return { value: Number(`${whole}.${fraction || '0'}`), fractionDigits: fraction.replace(/0+$/, '').length };
}

/** Kiểm một giá trị: âm → số nguyên/thập phân → khả năng lưu (cùng thứ tự `TargetRule.CheckValue` của server). */
function valueError(field: TargetField, n: ReadNumber): string | null {
  const rule = RULES[field];
  if (n.value < 0) return `Chỉ tiêu ${rule.label} không được âm.`; // @BR-f05b-thuc-don-chi-tieu-037
  if (n.fractionDigits > rule.decimals) {
    return rule.decimals === 0
      ? 'Chỉ tiêu bước là số nguyên.' // @BR-f05b-thuc-don-chi-tieu-039
      : `Chỉ tiêu ${rule.label} tối đa 1 chữ số thập phân.`; // @BR-f05b-thuc-don-chi-tieu-040
  }
  if (n.value > STORAGE_MAX) return `Chỉ tiêu ${rule.label} không hợp lệ.`; // vượt khả năng lưu — BR-041 không có mức trần
  return null;
}

export function parseTarget(field: TargetField, text: string): ParseResult {
  const rule = RULES[field];
  let t = text.trim();
  if (t === '') return { ok: true, value: null }; // @BR-f05b-thuc-don-chi-tieu-035
  if (t.toLowerCase().endsWith(rule.unit)) t = t.slice(0, -rule.unit.length).trim();

  const invalid: ParseResult = { ok: false, error: `Chỉ tiêu ${rule.label} không hợp lệ.` };
  const fromRequired: ParseResult = { ok: false, error: `Chỉ tiêu ${rule.label}: nhập giá trị "từ".` };
  if (TO_PREFIX.test(t)) return fromRequired; // @BR-f05b-thuc-don-chi-tieu-036: "đến 12.000"

  let kind: TargetKindCode;
  let parts: string[];
  if (FROM_PREFIX.test(t)) {
    kind = 'AtLeast';
    parts = [t.replace(FROM_PREFIX, '')];
  } else if (t.startsWith('–')) {
    return fromRequired; // "–12.000": khoảng thiếu "từ"
  } else if (RANGE.test(t)) {
    kind = 'Range';
    const [, a, b] = RANGE.exec(t)!;
    parts = [a, b];
  } else {
    kind = 'Exact';
    parts = [t];
  }

  const numbers = parts.map((p) => readNumber(field, p));
  if (numbers.some((n) => n === null)) return invalid; // vd. "khoảng 5 gram"
  for (const n of numbers as ReadNumber[]) {
    const error = valueError(field, n);
    if (error) return { ok: false, error };
  }

  const [from, to] = (numbers as ReadNumber[]).map((n) => n.value);
  if (kind === 'Range' && from > to) return { ok: false, error: `Chỉ tiêu ${rule.label}: "từ" đang lớn hơn "đến".` }; // @BR-f05b-thuc-don-chi-tieu-038
  return { ok: true, value: { kind, from, to: kind === 'Range' ? to : null } };
}

/** Số theo kiểu Việt: bước nhóm nghìn bằng ".", còn lại dấu phẩy thập phân. */
function formatNumber(field: TargetField, n: number): string {
  if (field === 'steps') return String(Math.round(n)).replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return String(n).replace('.', ',');
}

export function formatTarget(field: TargetField, t: TargetModel | null): string {
  if (!t) return '';
  const unit = field === 'steps' ? '' : ` ${RULES[field].unit}`;
  const from = formatNumber(field, t.from);
  switch (t.kind) {
    case 'Range':
      return `${from}–${formatNumber(field, t.to ?? t.from)}${unit}`;
    case 'AtLeast':
      return `Từ ${from}${unit}`;
    default:
      return `${from}${unit}`;
  }
}
