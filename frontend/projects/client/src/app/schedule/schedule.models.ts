import { MyDay, MyLogStatus, MyPhase, MySession, MyTarget } from '../plan/my-plan.models';
import { ddMM, targetText, weekdayLong } from '../plan/plan-format';

export type DayBadge = 'today' | 'todo' | 'rest' | 'paused' | 'done' | 'draft' | 'skipped';

// prototype HvLich BADGE; 'paused' *(suy ra)* — @BR-f11-hom-nay-lich-dinh-duong-007; 'done'/'draft'/'skipped' *(suy ra)* — @BR-f12-nhat-ky-checkin-043
export const BADGE_TEXT: Record<DayBadge, string> = {
  today: 'Hôm nay', todo: 'Chưa tập', rest: 'Nghỉ', paused: 'Tạm dừng', done: 'Đã tập', draft: 'Lưu dở', skipped: 'Bỏ buổi',
};

const LOG_BADGE: Record<MyLogStatus, DayBadge> = { Completed: 'done', Draft: 'draft', Skipped: 'skipped' };

/** prototype `window.__CLIENT__.restDay` — dòng phụ của ngày nghỉ trong danh sách ngày. */
export const REST_META = 'Nghỉ, đi bộ đủ số bước';

function addDays(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** prototype: "Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: …" */
export function phaseLine(p: MyPhase): string {
  // phase Đã kết thúc → tới ngày kết thúc thực tế (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te, như BR-f13-tien-do-hoc-vien-004)
  const end = p.status === 'Ended' && p.endedOn ? p.endedOn : p.endDate;
  const base = `${p.name}, ${ddMM(p.startDate)}–${ddMM(end)}. ${p.sessionsPerWeek} buổi mỗi tuần.`;
  return p.goal ? `${base} Mục tiêu: ${p.goal}.` : base;
}

/** Ngày đầu tuần n để gắn nhãn chip — lấy từ `weekStarts` của server (đã lùi theo ngày tạm dừng, spec §1); dự phòng khi thiếu: phaseStart + 7(n-1). */
export function weekStartOf(p: MyPhase, n: number): string {
  return p.weekStarts[n - 1] ?? addDays(p.startDate, 7 * (n - 1));
}

/** prototype: "Tuần 1 (30/11), hiện tại". */
export function weekChipLabel(p: MyPhase, n: number, current: number | null): string {
  return `Tuần ${n} (${ddMM(weekStartOf(p, n))})${n === current ? ', hiện tại' : ''}`;
}

export function dayBadge(d: MyDay): DayBadge {
  if (d.isPaused) return 'paused';
  if (d.sessions.length === 0) return 'rest';
  // @BR-f12-nhat-ky-checkin-043: ngày đã có nhật ký mang nhãn theo trạng thái nhật ký (buổi đầu tiên có nhật ký)
  const log = d.sessions.find((s) => s.logStatus)?.logStatus;
  if (log) return LOG_BADGE[log];
  return d.isToday ? 'today' : 'todo';
}

/** Tên ngày: các buổi (hai buổi chỉ khi coach đổi lịch sau khi dời — tech-design §7), "Tạm dừng", "Nghỉ". */
export function dayName(d: MyDay): string {
  if (d.isPaused) return 'Tạm dừng';
  return d.sessions.length ? d.sessions.map((s) => s.name).join(' + ') : 'Nghỉ';
}

/** prototype: "7 bài, Ngực + Vai + Tay sau" / restDay. */
export function dayMeta(d: MyDay): string {
  if (d.isPaused) return 'Phase đang tạm dừng'; // *(suy ra)*
  if (d.sessions.length === 0) return REST_META;
  const s = d.sessions[0];
  return s.muscleGroups ? `${s.exercises.length} bài, ${s.muscleGroups}` : `${s.exercises.length} bài`;
}

/** prototype: "Thứ Hai 30/11, tuần 1". */
export function sessionWhen(s: MySession, week: number): string {
  return `${weekdayLong(s.date)} ${ddMM(s.date)}, tuần ${week}`;
}

/** prototype: "{nhóm cơ}. Dụng cụ: {dụng cụ không lặp}". */
export function gearLine(s: MySession): string {
  const gear = [...new Set(s.exercises.map((e) => e.equipment))].join(', ');
  return s.muscleGroups ? `${s.muscleGroups}. Dụng cụ: ${gear}` : `Dụng cụ: ${gear}`;
}

/** @BR-f11-hom-nay-lich-dinh-duong-006 *(suy ra)*: buổi đã dời cho biết ngày gốc. */
export function movedFromText(s: MySession): string | null {
  return s.origin === s.date ? null : `Dời từ ${weekdayLong(s.origin)} ${ddMM(s.origin)}`;
}

/** prototype: option "Thứ Tư 02/12 (đang nghỉ)". */
export function moveOptionLabel(iso: string): string {
  return `${weekdayLong(iso)} ${ddMM(iso)} (đang nghỉ)`;
}

/** prototype: "Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập." — vế thiếu chỉ tiêu thì bỏ. */
export function restDayText(steps: MyTarget | null, water: MyTarget | null): string {
  const parts: string[] = [];
  const s = targetText('steps', steps).replace(/^Từ /, 'từ '); // "8.000–10.000" | "từ 8.000"
  const w = targetText('water', water).replace(/^Từ /, 'từ '); // "3 lít"
  if (s) parts.push(`đi bộ đủ ${s} bước`);
  if (w) parts.push(`uống ${w} nước`);
  parts.push('ăn theo thực đơn như ngày tập');
  const sentence = parts.join(', ');
  return `Ngày nghỉ. ${sentence.charAt(0).toUpperCase()}${sentence.slice(1)}.`;
}

/** Ngày chọn sẵn: hôm nay (nếu trong tuần), không thì ngày tập đầu tiên, không thì ngày đầu. */
export function defaultDay(days: MyDay[]): string | null {
  return (days.find((d) => d.isToday) ?? days.find((d) => d.sessions.length > 0) ?? days[0])?.date ?? null;
}

/** Số tuần xem được = số mốc tuần server gửi (@BR-f14-chinh-hanh-vi-nho-004 — có thể quá số tuần dự kiến). */
export const visibleWeeks = (p: MyPhase): number => Math.max(p.weekStarts.length, p.weeks);

/**
 * @ADR-f14-chinh-hanh-vi-nho-004: tuần chứa `today` theo mốc tuần của server (đã lùi theo tạm dừng) — tuần có mốc ≤ today lớn nhất, khi today chưa qua
 * ngày cuối của tuần đó (chỉ dùng để chọn mặc định và gắn nhãn "hiện tại").
 */
export function currentWeekOf(p: MyPhase, today: string): number | null {
  const n = lastStartedWeek(p, today);
  if (n === null) return null;
  const end = weekEndOf(p, n);
  return end === null || today <= end ? n : null;
}

/**
 * Ngày cuối thật của tuần n (tuần bị tạm dừng kéo dài): ngay trước mốc tuần n+1 của server; tuần cuối dự kiến → ngày kết thúc dự kiến (đã cộng ngày
 * dừng); phase đang tạm dừng mà chưa có mốc tuần sau → tuần kéo dài tới khi tiếp tục (null = mở); tuần quá hạn cuối → mốc + 6.
 */
function weekEndOf(p: MyPhase, n: number): string | null {
  const next = p.weekStarts[n];
  if (next) return addDays(next, -1);
  if (p.status === 'Paused') return null;
  if (n === p.weeks) return p.endDate;
  return addDays(weekStartOf(p, n), 6);
}

/** Tuần có mốc ≤ date lớn nhất (không chặn ngày cuối tuần) — null khi date trước tuần 1. */
function lastStartedWeek(p: MyPhase, date: string): number | null {
  let found: number | null = null;
  for (let n = 1; n <= visibleWeeks(p); n++) {
    if (weekStartOf(p, n) <= date) found = n; // ngày ISO so sánh được dạng chuỗi
  }
  return found;
}

/**
 * ?tuan= hợp lệ (1…số tuần xem được) → tuần đó; phase Đã kết thúc → tuần chứa ngày kết thúc thực tế (@BR-f14-chinh-hanh-vi-nho-008); phase Đang chạy quá
 * hạn → tuần chứa hôm nay (@BR-f14-chinh-hanh-vi-nho-005); còn lại tuần của hôm nay hoặc tuần cuối.
 */
export function initialWeek(p: MyPhase, requested: string | undefined, today: string): number {
  const n = Number(requested);
  const last = visibleWeeks(p);
  if (Number.isInteger(n) && n >= 1 && n <= last) return n;
  // @BR-f14-chinh-hanh-vi-nho-008
  if (p.status === 'Ended' && p.endedOn) return lastStartedWeek(p, p.endedOn) ?? 1; // kẹp 1…số tuần xem được (giữ hành vi F11)
  if (p.weekNumber !== null) return p.weekNumber;
  // @BR-f14-chinh-hanh-vi-nho-005
  if (p.status === 'Running' && today > p.endDate) return currentWeekOf(p, today) ?? last;
  return last;
}
