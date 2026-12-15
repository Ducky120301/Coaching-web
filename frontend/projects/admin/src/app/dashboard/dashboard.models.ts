import { BadgeTone } from '@coaching/shared';
import { PhaseStatus, addDays } from '../plans/plan.models';
import { formatVnDay, formatVnTime } from '../students/format';

/** @ADR-f08-dashboard-tien-do-006: API trả mã việc + tham số; file này ghép câu tiếng Việt theo prototype Admin-Dashboard. */
export type DashboardGroupKey = 'all' | 'review' | 'overdue' | 'missing' | 'ending' | 'noNext' | 'pending';
export type DashboardStatus = 'active' | 'pending' | 'paused' | 'ended';
export type DashboardStatusFilter = 'all' | DashboardStatus;
export type DashboardPhaseFilter = 'all' | 'running' | 'scheduled' | 'draft';
export type TaskKind = 'review' | 'overdue' | 'missingCheckIn' | 'missingLog' | 'ending' | 'noNext' | 'noPhase' | 'pending';

export interface DashboardGroup { key: DashboardGroupKey; count: number; }

export interface NextPhase { name: string; status: 'Draft' | 'Scheduled'; }

/** `review`: review chờ xem nộp sớm nhất (chỉ ở việc `review` — F09 Task 14, @BR-f09-review-tuan-058). */
export interface CoachTask {
  kind: TaskKind; weeks: number[] | null; days: number | null; sessions: number | null; nextPhase: NextPhase | null;
  review?: { phaseId: string; week: number } | null;
}

export interface PhasePosition {
  kind: 'week' | 'lastWeek' | 'startsOn' | 'overdue' | 'paused' | 'none';
  week: number | null;
  weeks: number | null;
  from: string | null;
  to: string | null;
  date: string | null;
  days: number | null;
}

export interface DashboardPhase { id: string; name: string; status: PhaseStatus; startDate: string; endDate: string; week: number | null; weeks: number; }

export interface LastActivity { kind: 'review' | 'checkIn' | 'log' | 'credentialsSent'; week: number | null; session: string | null; at: string; }

export interface DashboardRow {
  studentId: string;
  fullName: string;
  email: string;
  status: DashboardStatus;
  coachingStatus: string;
  accountStatus: string;
  phase: DashboardPhase | null;
  position: PhasePosition;
  tasks: CoachTask[];
  lastActivity: LastActivity | null;
}

/** GET /api/admin/dashboard — số đếm nhóm sau tìm/lọc (@BR-f08-dashboard-tien-do-014). */
export interface Dashboard { today: string; groups: DashboardGroup[]; rows: DashboardRow[]; }

export interface DashboardFilter { q: string; status: DashboardStatusFilter; phase: DashboardPhaseFilter; group: DashboardGroupKey; }

export interface RowAction { label: string; link: (string | number)[]; primary: boolean; }

/** Mục con dưới "Dashboard" ở rail — nhãn nguyên văn prototype; "Phase quá hạn" (suy ra, BR-002). */
export const GROUPS: readonly { key: DashboardGroupKey; label: string }[] = [
  { key: 'all', label: 'Tất cả' },
  { key: 'review', label: 'Review chờ xem' },
  { key: 'overdue', label: 'Phase quá hạn' },
  { key: 'missing', label: 'Thiếu log, check-in' },
  { key: 'ending', label: 'Sắp hết phase' },
  { key: 'noNext', label: 'Chưa có phase sau' },
  { key: 'pending', label: 'Chờ kích hoạt' },
];

/** @BR-f08-dashboard-tien-do-012: "Tất cả" không gồm học viên Đã kết thúc. */
export const STATUS_FILTERS: readonly { value: DashboardStatusFilter; label: string }[] = [
  { value: 'all', label: 'Tất cả' },
  { value: 'active', label: 'Đang coaching' },
  { value: 'pending', label: 'Chờ kích hoạt' },
  { value: 'paused', label: 'Tạm dừng' },
  { value: 'ended', label: 'Đã kết thúc' },
];

/** @BR-f08-dashboard-tien-do-013 */
export const PHASE_FILTERS: readonly { value: DashboardPhaseFilter; label: string }[] = [
  { value: 'all', label: 'Tất cả' },
  { value: 'running', label: 'Đang chạy' },
  { value: 'scheduled', label: 'Đã lên lịch' },
  { value: 'draft', label: 'Nháp' },
];

export const STATUS_LABEL: Record<DashboardStatus, string> = {
  active: 'Đang coaching', pending: 'Chờ kích hoạt', paused: 'Tạm dừng', ended: 'Đã kết thúc',
};

export const STATUS_TONE: Record<DashboardStatus, BadgeTone> = { active: 'ok', pending: 'warn', paused: 'paused', ended: 'ended' };

const dayMonth = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const lowerFirst = (text: string) => (text ? text[0].toLowerCase() + text.slice(1) : text);

export function asGroup(value: string | null): DashboardGroupKey {
  return GROUPS.find((g) => g.key === value)?.key ?? 'all';
}

/** @BR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-008: câu của một việc. */
export function taskText(t: CoachTask): string {
  switch (t.kind) {
    case 'review':
      return t.weeks!.length === 1 ? `Review tuần ${t.weeks![0]} chờ xem` : `${t.weeks!.length} review chờ xem (tuần ${t.weeks!.join(', ')})`;
    case 'overdue':
      return t.nextPhase
        ? `Quá ${t.days} ngày, ${t.nextPhase.name} ${t.nextPhase.status === 'Scheduled' ? 'đã lên lịch' : 'đang nháp'}`
        : `Quá ${t.days} ngày`;
    case 'missingCheckIn':
      return `Thiếu check-in ${t.days} ngày`;
    case 'missingLog':
      return `Thiếu nhật ký ${t.sessions} buổi`;
    case 'ending':
      return 'Sắp hết phase';
    case 'noNext':
      return 'Chưa có phase kế tiếp';
    case 'noPhase':
      return 'Chưa có phase nào';
    case 'pending':
      return 'Chưa kích hoạt tài khoản';
  }
}

/** @BR-f08-dashboard-tien-do-010: mọi việc theo thứ tự, câu sau viết thường ("Sắp hết phase, chưa có phase kế tiếp"). */
export function tasksText(tasks: CoachTask[]): string {
  if (tasks.length === 0) return 'Không có việc';
  return tasks.map((t, i) => (i === 0 ? taskText(t) : lowerFirst(taskText(t)))).join(', ');
}

/** @BR-f08-dashboard-tien-do-017: "Tuần 2/4, 17–23/11", "Tuần 4/4, kết thúc 29/11", "Bắt đầu 01/12", "Quá hạn 2 ngày", "Tạm dừng từ 15/11". */
export function positionText(p: PhasePosition): string {
  switch (p.kind) {
    case 'week': {
      const range = p.from!.slice(5, 7) === p.to!.slice(5, 7) ? `${p.from!.slice(8, 10)}–${dayMonth(p.to!)}` : `${dayMonth(p.from!)}–${dayMonth(p.to!)}`;
      return `Tuần ${p.week}/${p.weeks}, ${range}`;
    }
    case 'lastWeek':
      return `Tuần ${p.week}/${p.weeks}, kết thúc ${dayMonth(p.date!)}`;
    case 'startsOn':
      return `Bắt đầu ${dayMonth(p.date!)}`;
    case 'overdue':
      return `Quá hạn ${p.days} ngày`;
    case 'paused':
      return `Tạm dừng từ ${dayMonth(p.date!)}`;
    default:
      return 'Chưa có phase';
  }
}

/** @BR-f08-dashboard-tien-do-016: nhãn + "HH:mm hôm nay" / "HH:mm hôm qua" / "dd/MM" (giờ Việt Nam). */
export function activityText(a: LastActivity | null, today: string): string {
  if (!a) return 'Chưa có hoạt động';
  const label = a.kind === 'review' ? `Nộp review tuần ${a.week}`
    : a.kind === 'checkIn' ? 'Check-in'
      : a.kind === 'log' ? `Ghi ${a.session}`
        : 'Gửi thông tin đăng nhập';
  const day = formatVnDay(a.at);
  if (day === dayMonth(today)) return `${label} ${formatVnTime(a.at)} hôm nay`;
  if (day === dayMonth(addDays(today, -1))) return `${label} ${formatVnTime(a.at)} hôm qua`;
  return `${label} ${day}`;
}

/** Chấm màu của cột việc — nguyên văn dotFor của prototype (+ quá hạn = alert, suy ra). */
export function dotColor(tasks: CoachTask[]): string {
  const kinds = tasks.map((t) => t.kind);
  if (kinds.includes('review')) return 'var(--primary)';
  if (kinds.includes('missingCheckIn') || kinds.includes('missingLog')) return 'var(--warn)';
  if (kinds.includes('noNext') || kinds.includes('noPhase') || kinds.includes('overdue')) return 'var(--alert)';
  return tasks.length > 0 ? 'var(--muted)' : 'transparent';
}

/** Thao tác theo việc đầu tiên (tech-design UI); việc review mở màn AD06 của review cần xử lý (F09). */
export function rowAction(row: DashboardRow): RowAction {
  const profile = ['/hoc-vien', row.studentId];
  const plan = [...profile, 'giao-an'];
  const kinds = row.tasks.map((t) => t.kind);
  const noNext = kinds.includes('noNext') || kinds.includes('noPhase');
  switch (kinds[0]) {
    case 'review': {
      // @BR-f09-review-tuan-058 @ADR-f09-review-tuan-011: đích = review nộp sớm nhất (API Task 14); thiếu đích → màn review của học viên
      const target = row.tasks[0].review;
      return { label: 'Mở review', link: target ? [...profile, 'review', target.phaseId, target.week] : [...profile, 'review'], primary: true };
    }
    case 'overdue':
    case 'ending':
      return noNext ? { label: 'Soạn phase', link: plan, primary: false } : { label: 'Tổng kết phase', link: plan, primary: false };
    case 'noNext':
    case 'noPhase':
      return { label: 'Soạn phase', link: plan, primary: false };
    case 'pending':
      // Change 2026-12-15-gui-thong-tin-lan-dau-tren-dashboard: tài khoản chưa kích hoạt thì hoạt động duy nhất có thể có là lần gửi thông tin
      // (@BR-f08-dashboard-tien-do-016) → chưa có = chưa gửi lần nào
      return { label: row.lastActivity?.kind === 'credentialsSent' ? 'Gửi lại thông tin' : 'Gửi thông tin', link: profile, primary: false };
    default:
      return { label: 'Xem hồ sơ', link: profile, primary: false };
  }
}
