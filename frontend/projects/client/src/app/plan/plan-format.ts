import { MyExercise, MyTarget, MyUpcoming } from './my-plan.models';

/**
 * @ADR-f11-hom-nay-lich-dinh-duong-009: định dạng riêng của web học viên (không import từ projects/admin). CLAUDE.md: ngày `dd/MM`, tuần `dd/MM–dd/MM`,
 * số thập phân dấu phẩy. Ngày API là chuỗi `yyyy-MM-dd` (ngày Việt Nam) — đọc thẳng chuỗi, không qua múi giờ trình duyệt.
 */
const LONG = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
const SHORT = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];

function parts(iso: string): [number, number, number] {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  return [y, m, d];
}

function dayOfWeek(iso: string): number {
  const [y, m, d] = parts(iso);
  return new Date(Date.UTC(y, m - 1, d)).getUTCDay();
}

export function ddMM(iso: string): string {
  const [, m, d] = parts(iso);
  return `${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}`;
}

export function weekRange(startIso: string, endIso: string): string {
  return `${ddMM(startIso)}–${ddMM(endIso)}`;
}

export function weekdayLong(iso: string): string {
  return LONG[dayOfWeek(iso)];
}

export function weekdayShort(iso: string): string {
  return SHORT[dayOfWeek(iso)];
}

export function formatNumber(n: number, digits = 0): string {
  return n.toLocaleString('vi-VN', { maximumFractionDigits: digits });
}

export type TargetField = 'steps' | 'sleep' | 'water' | 'salt';

const UNIT: Record<TargetField, string> = { steps: '', sleep: ' giờ', water: ' lít', salt: ' g' };

/** Chỉ tiêu theo kiểu prototype: "8.000–10.000" (bước), "3 lít", "5 g", "Từ 7 giờ". */
export function targetText(kind: TargetField, t: MyTarget | null): string {
  if (!t) return '';
  const digits = kind === 'steps' ? 0 : 1;
  const from = formatNumber(t.from, digits);
  const unit = UNIT[kind];
  switch (t.kind) {
    case 'Range':
      return `${from}–${formatNumber(t.to ?? t.from, digits)}${unit}`;
    case 'AtLeast':
      return `Từ ${from}${unit}`;
    default:
      return `${from}${unit}`;
  }
}

export function restText(seconds: number): string {
  return seconds % 60 === 0 ? `${seconds / 60} phút` : `${seconds} giây`;
}

const range = (code: string) => code.replace('-', '–');

/** "3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút" (tech-design §3 UI HvLich). */
export function doseText(e: MyExercise): string {
  return `${e.sets} sets × ${range(e.reps)} reps · RIR ${range(e.rir)} · nghỉ ${restText(e.restSeconds)}`;
}

export function firstName(fullName: string): string {
  return fullName.trim().split(/\s+/).at(-1) ?? '';
}

/** @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch chỉ lộ tên + ngày hẹn (dùng ở Hôm nay và Lịch). */
export function upcomingText(u: MyUpcoming): string {
  return u.waitsForCurrent ? `${u.name} bắt đầu khi phase hiện tại kết thúc.` : `${u.name} bắt đầu ${ddMM(u.startDate)}.`;
}
