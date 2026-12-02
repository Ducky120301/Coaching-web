const CODE = /^\d+(-\d+)?$/;

/** Mỗi đầu khoảng thành 10 − x, xếp thấp–cao: "1-2" ↔ "8-9". */
function flip(code: string): string {
  if (!CODE.test(code)) return '';
  return code.split('-').map((x) => 10 - Number(x)).sort((a, b) => a - b).join('-');
}

// @BR-f05a-phase-buoi-tap-026: nhập một chỉ số, chỉ số còn lại tự tính (RIR + RPE = 10)
export function rpeFromRir(rir: string): string {
  return flip(rir);
}

export function rirFromRpe(rpe: string): string {
  return flip(rpe);
}

/** Mã API "8-10" → "8–10" như prototype. */
export function displayRange(code: string): string {
  return code.replace('-', '–');
}

/** 120 → "120s" (REST của prototype). */
export function restLabel(seconds: number): string {
  return `${seconds}s`;
}
