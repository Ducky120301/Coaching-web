/** Lỗi định dạng ô số liệu phía FE; còn lại (đủ 4 / trống 4, ≥ 0, 2 chữ số) Domain kiểm lại (BR-006, 007). */
export type NutritionProblem = 'invalid' | 'negative' | 'precision';
export type NutritionInput = number | null | NutritionProblem;

const NUMBER = /^\d+(?:[.,](\d+))?$/;

/**
 * @BR-f04-thu-vien-thuc-pham-006: "2,6" / "2.6" → 2.6; trống → null; âm → 'negative'; > 2 chữ số thập phân → 'precision';
 * khác → 'invalid'. Không chặn giá trị tối đa.
 */
export function parseNutrition(text: string): NutritionInput {
  const t = text.trim();
  if (!t) return null;
  const negative = t.startsWith('-');
  const body = negative ? t.slice(1).trim() : t;
  const m = NUMBER.exec(body);
  if (!m) return 'invalid';
  if (negative) return 'negative';
  if (m[1] !== undefined && m[1].length > 2) return 'precision';
  return Number(body.replace(',', '.'));
}

/** Hiển thị trong bảng: 1 chữ số thập phân (làm tròn nửa lên), dấu phẩy; không tính macro → "—". */
export function formatNutrition(value: number | null): string {
  if (value === null) return '—';
  // Làm tròn theo số mũ thập phân để 2.65 → 2.7 (tránh 2.65 * 10 = 26.499…)
  const rounded = Number(`${Math.round(Number(`${value}e1`))}e-1`);
  return rounded.toFixed(1).replace('.', ',');
}

/** Đổ vào ô nhập khi sửa: giữ đúng số đã lưu (tối đa 2 chữ số), dấu phẩy; null → "". */
export function formatNutritionInput(value: number | null): string {
  return value === null ? '' : `${value}`.replace('.', ',');
}
