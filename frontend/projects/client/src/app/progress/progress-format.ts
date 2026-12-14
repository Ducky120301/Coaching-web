import { MyProgressPhase, MyTrendWeek, TrendMetric } from './my-progress.models';

/** `yyyy-MM-dd` → `dd/MM`. */
export const dm = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const dmy = (iso: string) => `${dm(iso)}/${iso.slice(0, 4)}`;

/** @BR-f13-tien-do-hoc-vien-001 — chương trình không có tên (spec OQ-03). */
export const programLine = (start: string) => `Chương trình bắt đầu ${dmy(start)}.`;

/** Dòng nhỏ của thẻ phase (prototype "Phase 1, 13/10–09/11", "Phase 3, từ 08/12"); chờ phase hiện tại *(suy ra)*. */
export function phaseLine(p: MyProgressPhase): string {
  if (p.stage === 'Scheduled') {
    // @BR-f13-tien-do-hoc-vien-008
    return p.waitsForNumber != null ? `Phase ${p.number}, khi phase ${p.waitsForNumber} kết thúc` : `Phase ${p.number}, từ ${dm(p.start)}`;
  }
  // @BR-f13-tien-do-hoc-vien-004 @BR-f13-tien-do-hoc-vien-005
  return `Phase ${p.number}, ${dm(p.start)}–${dm(p.end!)}`;
}

export interface PhaseChip { text: string; tone: 'ended' | 'running' | 'paused' }

/** Chip trạng thái; phase Đã lên lịch không có chip (prototype). */
export function phaseChip(p: MyProgressPhase): PhaseChip | null {
  switch (p.stage) {
    case 'Ended': return { text: 'Đã kết thúc', tone: 'ended' };
    // @BR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-005
    case 'Running': return { text: p.overdueDays != null ? `Đang chạy, quá hạn ${p.overdueDays} ngày` : `Đang chạy, tuần ${p.week}/${p.weeks}`, tone: 'running' };
    // @BR-f13-tien-do-hoc-vien-007 — màu *(suy ra)*, tech-design OQ-01
    case 'Paused': return { text: `Tạm dừng từ ${dm(p.pausedSince!)}`, tone: 'paused' };
    default: return null;
  }
}

/** Thứ tự tab của prototype: Cân nặng, Bước, Giấc ngủ. */
export const METRICS: { key: TrendMetric; label: string }[] = [
  { key: 'weight', label: 'Cân nặng' }, { key: 'steps', label: 'Bước' }, { key: 'sleep', label: 'Giấc ngủ' },
];

const ONE_DECIMAL = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const INTEGER = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 });

/** @ADR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-015: server đã làm tròn; ở đây chỉ định dạng vi-VN. Không giá trị → "–" *(suy ra)*. */
export const formatValue = (metric: TrendMetric, v: number | null) =>
  v == null ? '–' : metric === 'steps' ? INTEGER.format(v) : ONE_DECIMAL.format(v);

/** @ADR-f13-tien-do-hoc-vien-006: % chiều cao cột = 15 + (v − min)/(max − min) × 70; min = max → 50 %; null giữ null (không cột). */
export function barHeights(values: (number | null)[]): (number | null)[] {
  const vals = values.filter((v): v is number => v != null);
  const min = Math.min(...vals);
  const max = Math.max(...vals);
  return values.map((v) => (v == null ? null : max === min ? 50 : Math.round(15 + ((v - min) / (max - min)) * 70)));
}

/** @BR-f13-tien-do-hoc-vien-013 */
export const weekLabel = (w: MyTrendWeek) => `P${w.phaseNumber} T${w.week}`;

/** @BR-f13-tien-do-hoc-vien-017 */
export const milestoneDate = (iso: string) => `Hiệu lực từ ${dm(iso)}`;
/** @BR-f13-tien-do-hoc-vien-019: chỉ ngày coach tạo, không lý do (spec OQ-01). */
export const editedLine = (iso: string) => `Coach sửa ${dm(iso)}.`;
