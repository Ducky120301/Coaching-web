import { AdminReviewWeek, WeekDay, WeekMetric, WeekSet } from './review.models';

const WEEKDAY = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
const LABEL: Record<WeekMetric['metric'], string> = { Weight: 'Cân nặng trung bình', Steps: 'Bước trung bình', Sleep: 'Ngủ trung bình',
  TrainingAdherence: 'Tuân thủ tập', DietAdherence: 'Tuân thủ ăn', Waist: 'Vòng eo trung bình' };

const day = (iso: string) => new Date(`${iso.slice(0, 10)}T00:00:00Z`);
/** Số thập phân dấu phẩy, bỏ số 0 thừa sau dấu phẩy ("72,4", "10", "0,3"). */
export const decimal = (n: number, digits = 1) => {
  const s = n.toFixed(digits);
  return (s.includes('.') ? s.replace(/0+$/, '').replace(/\.$/, '') : s).replace('.', ',');
};
/** Số thập phân dấu phẩy giữ đủ chữ số — bảng theo ngày của prototype ("7,0"). */
export const fixed = (n: number, digits = 1) => n.toFixed(digits).replace('.', ',');
export const thousand = (n: number) => Math.round(n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '.');
export const dayMonth = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
export const weekRange = (from: string, to: string) =>
  from.slice(5, 7) === to.slice(5, 7) ? `${from.slice(8, 10)}–${dayMonth(to)}` : `${dayMonth(from)}–${dayMonth(to)}`;
export const dayLabel = (iso: string) => `${WEEKDAY[day(iso).getUTCDay()]} ${dayMonth(iso)}`;

export function setsText(sets: WeekSet[] | null): string {
  if (!sets?.length) return '';
  const kg = sets[0].kg;
  if (kg === null) return `${sets.map((s) => s.reps).join(', ')} reps`;
  return sets.every((s) => s.kg === kg)
    ? `${decimal(kg)} kg × ${sets.map((s) => s.reps).join(', ')}`
    : sets.map((s) => `${decimal(s.kg ?? 0)} kg × ${s.reps}`).join(', ');
}

function value(m: WeekMetric, v: number | null): string {
  if (v === null) return '';
  switch (m.metric) {
    case 'Steps': return thousand(v);
    case 'Weight': return `${decimal(v)} kg`;
    case 'Sleep': return `${decimal(v)} giờ`;
    case 'Waist': return `${decimal(v)} cm`;
    default: return decimal(v);
  }
}

export interface MetricRow { label: string; goal: string; now: string; before: string; dot: 'ok' | 'warn' | 'none'; }

/** Dòng bảng "Chỉ tiêu và thực tế". Chấm: buổi/bước/ngủ so chỉ tiêu tối thiểu; cân, tuân thủ không chấm (tech-design OQ-07). */
export function metricRow(m: WeekMetric): MetricRow {
  const goal = m.targetText ?? (m.targetFrom === null ? '' : m.metric === 'Sleep' ? `Từ ${decimal(m.targetFrom)} giờ`
    : `${thousand(m.targetFrom)}${m.targetTo !== null ? `–${thousand(m.targetTo)}` : ''}`);
  const days = m.days < m.dayCount ? ` (${m.days}/${m.dayCount} ngày)` : '';
  const change = m.metric === 'Weight' && m.change !== null ? ` (${m.change > 0 ? '+' : '−'}${decimal(Math.abs(m.change))})` : '';
  const now = m.average === null ? 'chưa nhập' : `${value(m, m.average)}${change}${days}`;
  const graded = m.metric === 'Steps' || m.metric === 'Sleep';
  const dot = !graded || m.targetFrom === null || m.average === null ? 'none' : m.average >= m.targetFrom ? 'ok' : 'warn';
  return { label: LABEL[m.metric], goal, now, before: m.previous === null ? '' : value(m, m.previous), dot };
}

export function sessionCell(d: WeekDay): { text: string; tone: 'ok' | 'warn' | 'faint' } {
  if (!d.session) return { text: 'Nghỉ', tone: 'faint' };
  if (d.session.status === 'Completed') return { text: d.session.name, tone: 'ok' };
  if (d.session.status === 'Draft') return { text: `${d.session.name}, ${d.session.logged}/${d.session.total} bài`, tone: 'warn' };
  if (d.session.status === 'Skipped') return { text: `${d.session.name}, bỏ buổi`, tone: 'warn' };
  return { text: `${d.session.name}, chưa ghi`, tone: 'faint' };
}

/** @ADR-f09-review-tuan-012: /hoc-vien/:id/review → review Đã nộp nộp sớm nhất, không có thì review mới nhất có bản. */
export function pickEntry(weeks: AdminReviewWeek[]): { phaseId: string; week: number } | null {
  const submitted = weeks.filter((w) => w.status === 'Submitted').sort((a, b) => a.submittedAt!.localeCompare(b.submittedAt!));
  const pick = submitted[0] ?? weeks.filter((w) => w.submittedAt).sort((a, b) => b.submittedAt!.localeCompare(a.submittedAt!))[0];
  return pick ? { phaseId: pick.phaseId, week: pick.week } : null;
}
