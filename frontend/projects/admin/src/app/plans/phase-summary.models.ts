import { formatVnDayTime } from '../students/format';
import { METRIC_LABEL, metricValue } from '../students/progress-format';
import { MetricCode } from '../students/student.models';
import { PHASE_STATUS_LABEL, PhaseStatus, TargetModel, formatDateRange, formatDayMonth } from './plan.models';
import { formatTarget } from './target-text';

/** F10 — khớp PhaseSummaryDtos / PhaseChangeDtos (tech-design §3 API Contracts). Ngày "yyyy-MM-dd"; thời điểm ISO có offset. */
export type PhaseVerdict = 'Met' | 'NotMet' | 'NotEvaluated' | 'NoData';

export type PhaseResultMetric = MetricCode | 'sessions';

/** @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: một dòng "Kết quả so với chỉ tiêu". */
export interface PhaseResult {
  metric: PhaseResultMetric;
  target: TargetModel | null;
  targetText: string | null;
  start: number | null;
  end: number | null;
  planned: number | null;
  completed: number | null;
  verdict: PhaseVerdict;
}

/** @BR-f10-chuyen-phase-006: kết luận mới nhất + lúc / người sửa cuối. */
export interface PhaseConclusion {
  conclusion: string;
  updatedAt: string | null;
  updatedBy: string | null;
}

export interface NextPhaseSummary {
  id: string;
  name: string;
  status: PhaseStatus;
  startDate: string;
  weeks: number;
  sessionsPerWeek: number;
}

/** @ADR-f10-chuyen-phase-005: một dòng "Lịch sử trạng thái" (GET …/summary → history, cũ → mới). */
export interface PhaseHistoryItem {
  occurredAt: string;
  action: string;
  from: PhaseStatus | null;
  to: PhaseStatus | null;
  actorName: string;
  bySystem: boolean;
  reason: string | null;
  versionNumber: number | null;
  effectiveDate: string | null;
  label: string | null;
  weeksAdded: number | null;
  previousEnd: string | null;
  newEnd: string | null;
  pausedDays: number | null;
  previousStart: string | null;
  newStart: string | null;
}

/** @ADR-f10-chuyen-phase-006: GET /api/admin/phases/{id}/summary. */
export interface PhaseSummaryView {
  id: string;
  studentId: string;
  studentName: string;
  coachingStatus: string;
  name: string;
  status: PhaseStatus;
  version: string;
  today: string;
  startDate: string;
  endDate: string;
  weeks: number;
  weekOf: number | null;
  pausedSince: string | null;
  endedOn: string | null;
  results: PhaseResult[];
  conclusion: PhaseConclusion | null;
  nextPhaseNote: string | null;
  nextPhase: NextPhaseSummary | null;
  history: PhaseHistoryItem[];
}

/** @BR-f10-chuyen-phase-006: PUT …/conclusion. */
export interface ReviseConclusionBody {
  conclusion: string;
}

export type SummaryTone = 'ok' | 'paused' | 'ended' | 'warn';

/** Nhãn dòng — nguyên văn prototype AdChuyenPhase ("Cân nặng TB", "Vòng eo", "Bước TB", "Buổi hoàn thành", "Ngủ TB"); tuân thủ *(suy ra)* theo AdHoSo. */
export const RESULT_LABEL: Record<PhaseResultMetric, string> = {
  weight: 'Cân nặng TB',
  waist: 'Vòng eo',
  steps: 'Bước TB',
  sessions: 'Buổi hoàn thành',
  sleep: 'Ngủ TB',
  trainingAdherence: METRIC_LABEL.trainingAdherence,
  dietAdherence: METRIC_LABEL.dietAdherence,
};

/** "Đạt" / "Chưa đạt" nguyên văn prototype; "Chưa có số liệu" theo spec BR-f10-chuyen-phase-028; không tự chấm → "—" *(suy ra)*. */
export const VERDICT_LABEL: Record<PhaseVerdict, string> = { Met: 'Đạt', NotMet: 'Chưa đạt', NoData: 'Chưa có số liệu', NotEvaluated: '—' };

/** Số ngày từ `from` tới `to` trên DateOnly (không lệch múi giờ). */
export function daysBetween(from: string, to: string): number {
  const utc = (d: string) => {
    const [y, m, day] = d.split('-').map(Number);
    return Date.UTC(y, m - 1, day);
  };
  return Math.round((utc(to) - utc(from)) / 86_400_000);
}

/** Cột "Chỉ tiêu": chữ cân nặng nguyên văn; bước / ngủ theo mẫu ô chỉ tiêu; buổi = "N buổi"; không có → "—". */
export function resultTarget(r: PhaseResult): string {
  if (r.metric === 'sessions') return r.planned === null ? '—' : `${r.planned} buổi`;
  if (r.targetText) return r.targetText;
  if (!r.target) return '—';
  return formatTarget(r.metric === 'steps' ? 'steps' : 'sleep', r.target);
}

/** Cột "Đầu phase" — buổi hoàn thành để trống như prototype. */
export function resultStart(r: PhaseResult): string {
  return r.metric === 'sessions' ? '' : metricValue(r.metric, r.start);
}

/** Cột "Cuối phase" — buổi hoàn thành "19/20" như prototype. */
export function resultEnd(r: PhaseResult): string {
  return r.metric === 'sessions' ? `${r.completed ?? 0}/${r.planned ?? 0}` : metricValue(r.metric, r.end);
}

/** Dòng dưới tiêu đề — prototype "Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày."; quá hạn / tạm dừng / đã kết thúc *(suy ra)*. */
export function summaryLead(s: PhaseSummaryView): string {
  const end = s.status === 'Ended' && s.endedOn ? s.endedOn : s.endDate;
  const base = `${s.studentName}, ${formatDateRange(s.startDate, end)}.`;
  switch (s.status) {
    case 'Running': {
      const left = daysBetween(s.today, s.endDate);
      return left >= 0 ? `${base} Còn ${left} ngày.` : `${base} Quá hạn ${-left} ngày.`;
    }
    case 'Paused':
      return s.pausedSince ? `${base} Tạm dừng từ ${formatDayMonth(s.pausedSince)}.` : base;
    case 'Ended':
      return s.endedOn ? `${base} Đã kết thúc ${formatDayMonth(s.endedOn)}.` : base;
    default:
      return base;
  }
}

/** Chip trạng thái — prototype "Đang chạy, tuần 4/4" (okBg/okInk); Tạm dừng / Đã kết thúc *(suy ra)* theo PHASE_STATUS_TONE. */
export function summaryBadge(s: PhaseSummaryView): { text: string; tone: SummaryTone } {
  const week = s.weekOf ? `, tuần ${s.weekOf}/${s.weeks}` : '';
  switch (s.status) {
    case 'Running':
      return { text: `Đang chạy${week}`, tone: 'ok' };
    case 'Paused':
      return { text: `Tạm dừng${week}`, tone: 'paused' };
    case 'Ended':
      return { text: 'Đã kết thúc', tone: 'ended' };
    default:
      return { text: PHASE_STATUS_LABEL[s.status], tone: 'warn' };
  }
}

/** Thẻ "Phase kế tiếp" — prototype "Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần."; Nháp *(suy ra)*. */
export function nextPhaseText(n: NextPhaseSummary): string {
  return `${PHASE_STATUS_LABEL[n.status]}, bắt đầu ${formatDayMonth(n.startDate)}. ${n.weeks} tuần, ${n.sessionsPerWeek} buổi mỗi tuần.`;
}

/** "Lịch sử trạng thái" — prototype "29/10 00:00 Đang chạy", "27/10 15:20 Đã lên lịch, coach phát hành"; dòng F10 / phiên bản *(suy ra)*. */
function historyBody(h: PhaseHistoryItem): string {
  const at = formatVnDayTime(h.occurredAt);
  const status = h.to ? PHASE_STATUS_LABEL[h.to] : null;
  const reason = h.reason && !h.action.startsWith('phase.version') ? `, lý do: ${h.reason}` : '';
  const day = (d: string | null) => (d ? formatDayMonth(d) : '—');
  switch (h.action) {
    case 'phase.published':
      return `${at} ${status}, coach phát hành`;
    case 'phase.paused':
      return `${at} Tạm dừng${reason}`;
    case 'phase.resumed':
      return `${at} Đang chạy lại sau ${h.pausedDays ?? 0} ngày tạm dừng, kết thúc ${day(h.newEnd)}${reason}`;
    case 'phase.extended':
      return `${at} Gia hạn ${h.weeksAdded ?? 0} tuần, kết thúc ${day(h.previousEnd)} → ${day(h.newEnd)}${reason}`;
    case 'phase.shifted':
      return `${at} Lùi ngày bắt đầu ${day(h.previousStart)} → ${day(h.newStart)}`;
    case 'phase.version_created':
    case 'phase.version_applied':
    case 'phase.version_updated':
    case 'phase.version_cancelled':
      return `${at} ${h.label ?? h.action} Bản ${h.versionNumber ?? ''}`.trimEnd();
    default:
      return `${at} ${status ?? h.label ?? h.action}${reason}`;
  }
}

/** @BR-f10-chuyen-phase-029: mỗi dòng lịch sử ghi người thực hiện — " · <tên>" hoặc " · Hệ thống" khi hệ thống tự chuyển. */
export function historyText(h: PhaseHistoryItem): string {
  return `${historyBody(h)} · ${h.bySystem ? 'Hệ thống' : h.actorName}`;
}

/** Dòng mờ dưới ô kết luận (phase Đã kết thúc): "Sửa lần cuối dd/MM HH:mm · <người>" — giờ Việt Nam cho cả +00:00 lẫn +07:00; không có → null. */
export function conclusionEditText(c: PhaseConclusion | null): string | null {
  if (!c?.updatedAt) return null;
  return `Sửa lần cuối ${formatVnDayTime(c.updatedAt)}${c.updatedBy ? ` · ${c.updatedBy}` : ''}`;
}

/** @ADR-f10-chuyen-phase-003: một phase Đã lên lịch bị lùi trong đề xuất (server tính). */
export interface ShiftItem {
  phaseId: string;
  name: string;
  previousStart: string;
  newStart: string;
}

/** @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: GET …/extend-preview?weeks=. */
export interface ShiftPreview {
  newEndDate: string;
  shifts: ShiftItem[];
}

export interface ResumeSession {
  date: string;
  name: string;
}

/** @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024: GET …/resume-preview. */
export interface ResumePreview {
  resumeOn: string;
  pausedDays: number;
  newEndDate: string;
  remainingSessions: ResumeSession[];
  shifts: ShiftItem[];
}

/** Một dòng đề xuất lùi coach đã xem và xác nhận (gửi lại nguyên văn — NFR-f10-chuyen-phase-003). */
export interface ConfirmedShift {
  phaseId: string;
  newStart: string;
}

export interface ExtendPhaseBody {
  version: string;
  weeks: number;
  reason: string | null;
  shifts: ConfirmedShift[];
}

export interface PausePhaseBody {
  version: string;
  reason: string | null;
}

export interface ResumePhaseBody {
  version: string;
  scheduleConfirmed: boolean;
  reason: string | null;
  shifts: ConfirmedShift[];
}

/** Prototype "Phase 3 dời sang 04/12." — mỗi phase bị lùi một câu (mở đầu bằng dấu cách để nối sau câu trước). */
export function shiftText(shifts: ShiftItem[]): string {
  return shifts.map((s) => ` ${s.name} dời sang ${formatDayMonth(s.newStart)}.`).join('');
}
