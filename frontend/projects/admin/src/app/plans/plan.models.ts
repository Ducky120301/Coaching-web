import { BadgeTone } from '@coaching/shared';
import { FoodGroup, FoodUnit } from '../foods/food.models';
import { formatDateOnly } from '../students/format';

/** F05a — khớp PhaseDtos (tech-design API Contracts). Ngày là DateOnly "yyyy-MM-dd"; reps/rir/rpe là mã dấu "-" ("8-10"), FE hiển thị "–". */
export type PhaseStatus = 'Draft' | 'Scheduled' | 'Running' | 'Paused' | 'Ended'; // @ADR-f10-chuyen-phase-001

/** GET /api/admin/students/{studentId}/phases — theo ngày bắt đầu rồi tên. */
export interface PhaseListItem {
  id: string;
  name: string;
  startDate: string;
  endDate: string;
  weeks: number;
  status: PhaseStatus;
  /** @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế (giờ Việt Nam) — chỉ có khi Kết thúc. */
  endedOn?: string | null;
  /** Số tuần đã chạy tới ngày kết thúc thực tế — chỉ có khi Kết thúc (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te). */
  endedWeeks?: number | null;
}

/**
 * @ADR-f05c-nhan-ban-phase-009: GET /api/admin/phases?q= — một dòng phase nguồn (mọi học viên của coach), đã sắp theo ngày bắt đầu
 * giảm dần rồi tên học viên, tên phase (server).
 */
export interface PhaseSearchItem {
  phaseId: string;
  phaseName: string;
  status: PhaseStatus;
  startDate: string;
  endDate: string;
  weeks: number;
  studentId: string;
  studentName: string;
}

/** @ADR-f05c-nhan-ban-phase-009: POST /api/admin/students/{studentId}/phases/clone — startDate "yyyy-MM-dd", null khi chưa nhập. */
export interface ClonePhaseBody {
  sourcePhaseId: string | null;
  startDate: string | null;
}

/** @ADR-f05c-nhan-ban-phase-009: panel nhân bản chỉ hiện 50 dòng đầu, nhiều hơn thì gợi ý gõ từ khoá. */
export const CLONE_RESULT_LIMIT = 50;

export interface WeekRange {
  number: number;
  start: string;
  end: string;
}

/** Bài trong buổi = bản chụp thư viện lúc thêm (@BR-f05a-phase-buoi-tap-032) + liều. */
export interface SessionExercise {
  id: string;
  position: number;
  exerciseId: string;
  name: string;
  muscleGroup: string;
  equipment: string;
  videoUrl: string | null;
  sets: number;
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
  note: string | null;
}

/** `weekday`: 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp (@ADR-f05a-phase-buoi-tap-002). */
export interface PhaseSession {
  id: string;
  position: number;
  name: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: SessionExercise[];
}

/** F05b — mã nhóm/đơn vị thực phẩm của F04 (không định nghĩa lại). */
export type FoodGroupCode = FoodGroup;
export type FoodUnitCode = FoodUnit;

/** kcal/Carb/Fat/Protein chưa làm tròn (@BR-f05b-thuc-don-chi-tieu-018 — làm tròn khi trình bày bằng formatMacro). */
export interface Macro {
  kcal: number;
  carb: number;
  fat: number;
  protein: number;
}

/**
 * Món = bản chụp thực phẩm lúc thêm (@BR-f05b-thuc-don-chi-tieu-010) + lượng. `per`: số liệu trên 100g (gram) / 1 đơn vị, null = không
 * tính macro. `quantity` null = coach chưa nhập (đổi món không tự tính được — Task 8). `amounts` do server trả, web tính lại bằng
 * itemAmounts khi đang sửa.
 */
export interface MealItemModel {
  id?: string;
  originalItemId?: string | null;
  foodId: string;
  name: string;
  group: FoodGroupCode;
  unit: FoodUnitCode;
  quantity: number | null;
  per: Macro | null;
  amounts?: Macro;
  differsFromOriginal?: boolean;
}

/** Bữa; giờ "HH:mm" hoặc null (@BR-f05b-thuc-don-chi-tieu-003). */
export interface MealModel {
  id?: string;
  originalMealId?: string | null;
  name: string;
  startTime: string | null;
  endTime: string | null;
  items: MealItemModel[];
  totals?: Macro;
  differsFromOriginal?: boolean;
}

/** @BR-f05b-thuc-don-chi-tieu-001: thực đơn duy nhất của phase; `totals` = tổng ngày. */
export interface MenuModel {
  meals: MealModel[];
  totals: Macro;
}

/** Thực đơn trống (phase mới, phase có trước F05b — NFR-f05b-thuc-don-chi-tieu-003). */
export const EMPTY_MENU: MenuModel = { meals: [], totals: { kcal: 0, carb: 0, fat: 0, protein: 0 } };

/** @ADR-f05b-thuc-don-chi-tieu-011: mã nhóm thực phẩm bổ sung (tên enum server). */
export type SupplementGroupCode = 'PreWorkout' | 'PostWorkout' | 'Vitamin' | 'Micronutrient';

/** Thực phẩm bổ sung (GET có `schedule` suy ra từ nhóm; PUT bỏ qua `schedule`). Không có Id — thay trọn danh sách mỗi lần lưu. */
export interface SupplementModel {
  name: string;
  dose: string | null;
  group: SupplementGroupCode;
  timing: string | null;
  schedule?: 'TrainingDays' | 'EveryDay';
}

/** @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033: thứ tự nhóm + chữ phụ ngày áp dụng. */
export const SUPPLEMENT_GROUPS: { code: SupplementGroupCode; label: string; scheduleLabel: string }[] = [
  { code: 'PreWorkout', label: 'Pre-workout', scheduleLabel: 'Chỉ ngày tập' },
  { code: 'PostWorkout', label: 'Post-workout', scheduleLabel: 'Chỉ ngày tập' },
  { code: 'Vitamin', label: 'Vitamin', scheduleLabel: 'Hằng ngày' },
  { code: 'Micronutrient', label: 'Vi chất', scheduleLabel: 'Hằng ngày' },
];

/** @ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu — một số (Exact), khoảng từ–đến (Range), chỉ có "từ" (AtLeast); `to` null trừ Range. */
export type TargetKindCode = 'Exact' | 'Range' | 'AtLeast';

export interface TargetModel {
  kind: TargetKindCode;
  from: number;
  to: number | null;
}

/** @BR-f05b-thuc-don-chi-tieu-035: mọi chỉ tiêu không bắt buộc (null = chưa đặt); cân nặng là chữ tự do (@BR-f05b-thuc-don-chi-tieu-042). */
export interface TargetsModel {
  steps: TargetModel | null;
  sleep: TargetModel | null;
  water: TargetModel | null;
  salt: TargetModel | null;
  weight: string | null;
}

export const EMPTY_TARGETS: TargetsModel = { steps: null, sleep: null, water: null, salt: null, weight: null };

/** @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: 5 chỉ số check-in, mã API. */
export type CheckInMetricCode = 'Weight' | 'Steps' | 'Sleep' | 'Adherence' | 'Waist';

/** @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: Vòng eo mỗi tuần, còn lại mỗi ngày (server trả theo thứ tự cố định). */
export interface CheckInMetricModel {
  code: CheckInMetricCode;
  frequency: 'Daily' | 'Weekly';
}

/** Nhãn checkbox của tab "Check-in và chỉ tiêu", đúng thứ tự prototype `AdSoanGiaoAn`. */
export const CHECKIN_METRICS: readonly { code: CheckInMetricCode; label: string }[] = [
  { code: 'Weight', label: 'Cân nặng' },
  { code: 'Steps', label: 'Bước' },
  { code: 'Sleep', label: 'Ngủ' },
  { code: 'Adherence', label: 'Tuân thủ tập và ăn' },
  { code: 'Waist', label: 'Vòng eo (mỗi tuần)' },
];

/** @BR-f05b-thuc-don-chi-tieu-046: phase mới có sẵn 4 chỉ số, Vòng eo chưa chọn. */
export const DEFAULT_CHECKIN_METRICS: readonly CheckInMetricModel[] = [
  { code: 'Weight', frequency: 'Daily' },
  { code: 'Steps', frequency: 'Daily' },
  { code: 'Sleep', frequency: 'Daily' },
  { code: 'Adherence', frequency: 'Daily' },
];

/** GET /api/admin/phases/{id}. */
export interface PhaseDetail {
  id: string;
  studentId: string;
  name: string;
  startDate: string;
  endDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  scheduleNote: string | null;
  status: PhaseStatus;
  /** @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế (giờ Việt Nam) — chỉ có khi Kết thúc. */
  endedOn?: string | null;
  /** @BR-f10-chuyen-phase-015: ngày tạm dừng (null = không tạm dừng). */
  pausedSince?: string | null;
  weekRanges: WeekRange[];
  sessions: PhaseSession[];
  version: string;
  /** @ADR-f05b-thuc-don-chi-tieu-002 (Task 4/5/6 thêm originalMenu, supplements, targets, checkInMetrics). */
  menu: MenuModel;
  /** @BR-f05b-thuc-don-chi-tieu-026: null = chưa chốt thực đơn gốc (bản gốc không cờ, không lineage). */
  originalMenu: MenuModel | null;
  /** @BR-f05b-thuc-don-chi-tieu-034: theo thứ tự coach sắp. */
  supplements: SupplementModel[];
  /** @ADR-f05b-thuc-don-chi-tieu-009 @ADR-f05b-thuc-don-chi-tieu-010 */
  targets: TargetsModel;
  checkInMetrics: CheckInMetricModel[];
  /** @ADR-f06b-phien-ban-giao-an-007: bản đang áp dụng (null = phase chưa có phiên bản). */
  currentVersion?: PhaseVersionMeta | null;
  /** @BR-f06b-phien-ban-giao-an-012: bản chờ hiệu lực (tối đa một). */
  pendingVersion?: PendingVersionMeta | null;
}

/** Thông tin phase gửi lên (POST và phần đầu của PUT). `startDate` null → server báo phase.start_required. */
export interface PhaseInfoBody {
  name: string;
  startDate: string | null;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  scheduleNote: string | null;
}

export type CreatePhaseBody = PhaseInfoBody;

/** Dòng không `id` = bài mới (server chụp thư viện). Chỉ gửi RIR — RPE suy ra ở server (@ADR-f05a-phase-buoi-tap-004). */
export interface SessionExerciseBody {
  id: string | null;
  exerciseId: string;
  sets: number | null;
  reps: string | null;
  rir: string | null;
  restSeconds: number | null;
  note: string | null;
}

export interface SessionBody {
  id: string | null;
  name: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: SessionExerciseBody[];
}

/** PUT — một món: không `id` = món mới (server chụp lại thư viện, BR-010); `originalItemId` nối với món gốc (ADR-008). */
export interface MealItemBody {
  id: string | null;
  originalItemId: string | null;
  foodId: string;
  quantity: number;
}

/** PUT — một bữa; giờ "HH:mm" hoặc null (BR-003). */
export interface MealBody {
  id: string | null;
  originalMealId: string | null;
  name: string;
  startTime: string | null;
  endTime: string | null;
  items: MealItemBody[];
}

/** PUT — thực phẩm bổ sung; server suy ra `schedule` (ADR-f05b-thuc-don-chi-tieu-011). */
export type SupplementBody = Omit<SupplementModel, 'schedule'>;

/** Body PUT /api/admin/phases/{id}: F05a + phần F05b (null/thiếu = giữ nguyên). */
export interface SavePhaseBody extends PhaseInfoBody {
  sessions: SessionBody[];
  version: string;
  meals?: MealBody[];
  pinOriginalMenu?: boolean;
  supplements?: SupplementBody[];
  targets?: TargetsModel;
  checkInMetrics?: CheckInMetricCode[];
}

/** GET /api/admin/phase-exercise-defaults/{exerciseId} (@ADR-f05a-phase-buoi-tap-005). */
export interface PhaseExerciseDefaults {
  exerciseId: string;
  name: string;
  muscleGroup: string;
  equipment: string;
  videoUrl: string | null;
  sets: number;
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
}

// @BR-f05a-phase-buoi-tap-018: kiểu buổi + nhóm cơ gợi ý (STYPES của prototype AdSoanGiaoAn)
export const SESSION_TYPES: readonly { code: string; muscles: string }[] = [
  { code: 'PUSH', muscles: 'Ngực + Vai + Tay sau' },
  { code: 'PULL', muscles: 'Lưng + Vai sau + Tay trước' },
  { code: 'LEGS', muscles: 'Đùi trước + Đùi sau + Mông + Bắp chân' },
  { code: 'UPPER', muscles: 'Ngực + Lưng + Vai + Tay' },
  { code: 'LOWER', muscles: 'Đùi trước + Đùi sau + Mông' },
  { code: 'FULL BODY', muscles: 'Toàn thân' },
  { code: 'POS', muscles: 'Vai sau + Đùi sau + Mông' },
  { code: 'ANT', muscles: 'Ngực + Vai trước + Đùi trước' },
  { code: 'ARMS', muscles: 'Tay trước + Tay sau' },
  { code: 'CHEST + BACK', muscles: 'Ngực + Lưng' },
  { code: 'SHOULDERS + ARMS', muscles: 'Vai + Tay' },
  { code: 'GLUTES', muscles: 'Mông + Đùi sau' },
  { code: 'QUADS', muscles: 'Đùi trước + Bắp chân' },
];

export function defaultMuscles(code: string | null): string | null {
  return SESSION_TYPES.find((t) => t.code === code)?.muscles ?? null;
}

// Bộ giá trị liều (@BR-f05a-phase-buoi-tap-023 → 027), mã "-" như API
export const SETS_OPTIONS: readonly number[] = [1, 2, 3, 4, 5, 6];
export const REPS_OPTIONS: readonly string[] = ['5-6', '6-8', '8-10', '8-12', '8-20', '10-12', '10-15', '12-15', '15-20', '20-30', 'AMRAP'];
export const RIR_OPTIONS: readonly string[] = ['0', '1', '2', '3', '4', '0-1', '1-2', '2-3'];
export const RPE_OPTIONS: readonly string[] = ['6', '7', '8', '9', '10', '7-8', '8-9', '9-10'];
export const REST_OPTIONS: readonly number[] = [45, 60, 90, 120, 150, 180, 240];
export const DURATION_OPTIONS: readonly number[] = [45, 60, 75];
/** @BR-f05a-phase-buoi-tap-005: 1–52 tuần. */
export const WEEK_OPTIONS: readonly number[] = Array.from({ length: 52 }, (_, i) => i + 1);
/** @BR-f05a-phase-buoi-tap-012: 1–7 buổi mỗi tuần. */
export const SESSIONS_PER_WEEK_OPTIONS: readonly number[] = [1, 2, 3, 4, 5, 6, 7];
/** Index = `weekday` của API (0 = Thứ Hai). Nhãn theo DOW của prototype. */
export const WEEKDAY_LABELS: readonly string[] = ['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'Chủ nhật'];

/** @BR-f05a-phase-buoi-tap-034: liều mặc định khi thư viện không có giá trị hợp lệ (3 / 8–10 / 1–2 / 120). */
export const DEFAULT_DOSE = { sets: 3, reps: '8-10', rir: '1-2', restSeconds: 120 } as const;

export const PHASE_STATUS_LABEL: Record<PhaseStatus, string> = {
  Draft: 'Nháp',
  Scheduled: 'Đã lên lịch',
  Running: 'Đang chạy',
  Paused: 'Tạm dừng',
  Ended: 'Đã kết thúc',
};

// @ADR-f10-chuyen-phase-001: Tạm dừng dùng nền --pausedBg (tech-design §3 UI)
export const PHASE_STATUS_TONE: Record<PhaseStatus, BadgeTone> = { Draft: 'paused', Scheduled: 'warn', Running: 'ok', Paused: 'paused', Ended: 'ended' };

/** @BR-f05a-phase-buoi-tap-031: học viên Đã kết thúc thì chỉ xem. */
export const STUDENT_ENDED_NOTICE = 'Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.';

const pad = (n: number) => String(n).padStart(2, '0');

/** "2026-11-30" → "30/11". */
export function formatDayMonth(date: string): string {
  const [, month, day] = date.split('-');
  return `${day}/${month}`;
}

/** "30/11–27/12" (định dạng tuần CLAUDE.md). */
export function formatDateRange(start: string, end: string): string {
  return `${formatDayMonth(start)}–${formatDayMonth(end)}`;
}

/** Cộng ngày trên DateOnly, không lệch múi giờ. */
export function addDays(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** @BR-f05a-phase-buoi-tap-007 (hiển thị trước khi lưu; server là nguồn chuẩn). */
export function phaseEndDate(start: string, weeks: number): string {
  return addDays(start, 7 * weeks - 1);
}

export function todayIso(now: Date = new Date()): string {
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}

/** @ADR-f06a-phat-hanh-vong-doi-011: GET /api/admin/phases/{id}/publish-check — một dòng "Kiểm tra trước khi phát hành". */
export type PublishCheckLevel = 'ok' | 'warn' | 'block';

export interface PublishCheckItem {
  level: PublishCheckLevel;
  code: string;
  text: string;
  sessions: string[];
  /** Chỉ có ở `exercise_without_video` — link "Thêm video" mở sửa bài trong thư viện. */
  exerciseId: string | null;
}

/** Ngày học viên mở app đầu tiên = max(ngày bắt đầu, hôm nay) — server tính. */
export interface PublishPreview {
  date: string;
  session: { name: string; exerciseCount: number; durationMinutes: number | null } | null;
  goal: string | null;
}

export interface PublishCheck {
  phaseId: string;
  phaseName: string;
  status: PhaseStatus;
  version: string;
  /** IClock.Today (giờ Việt Nam) — chọn lựa chọn "Khi nào phát hành". */
  today: string;
  startDate: string;
  endDate: string;
  weeks: number;
  sessionsPerWeek: number;
  programHasRunning: boolean;
  runningPhaseName: string | null;
  /** = không có dòng `block`. */
  canPublish: boolean;
  items: PublishCheckItem[];
  preview: PublishPreview;
  /** Chỉ có khi ngày bắt đầu sau hôm nay: xem trước nếu chọn "Phát hành ngay" (PO chốt 2026-12-05). */
  previewToday?: PublishPreview | null;
}

/** POST /api/admin/phases/{id}/publish. */
export interface PublishBody {
  version: string;
  startToday: boolean;
}

const WEEKDAY_NAMES = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'] as const;

/** "2026-12-08" → "Thứ Ba" (tính trên DateOnly, không lệch múi giờ). */
export function weekdayName(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  return WEEKDAY_NAMES[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
}

export function toSessionBody(s: PhaseSession): SessionBody {
  return {
    id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups, durationMinutes: s.durationMinutes, note: s.note, weekday: s.weekday,
    exercises: s.exercises.map((e) => ({
      id: e.id, exerciseId: e.exerciseId, sets: e.sets, reps: e.reps, rir: e.rir, restSeconds: e.restSeconds, note: e.note,
    })),
  };
}

/** Bản phase hiện tại thành body PUT (Task 8: thêm buổi = GET → toSaveBody → push → PUT). */
export function toSaveBody(d: PhaseDetail): SavePhaseBody {
  return {
    name: d.name, startDate: d.startDate, weeks: d.weeks, sessionsPerWeek: d.sessionsPerWeek, goal: d.goal, scheduleNote: d.scheduleNote,
    version: d.version, sessions: d.sessions.map(toSessionBody),
  };
}

/** @ADR-f06a-phat-hanh-vong-doi-011: POST /api/admin/phases/{id}/unschedule. */
export interface UnschedulePhaseBody {
  version: string;
}

/** @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-025: nextStart null = hôm nay (server mặc định). @ADR-f10-chuyen-phase-004: kết luận bắt buộc. */
export interface EndPhaseBody {
  version: string;
  nextStart: 'today' | 'scheduled' | null;
  /** @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn, đã trim; null = không ghi. */
  reason: string | null;
  /** @BR-f10-chuyen-phase-002 */
  conclusion: string;
  /** @BR-f10-chuyen-phase-007: null = không ghi. */
  nextPhaseNote: string | null;
}

/** @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-026: phase kế tiếp chạy trong cùng lần kết thúc. */
export interface EndPhaseNext {
  phaseId: string;
  phaseName: string;
  startDate: string;
  /** true = chọn/mặc định hôm nay nhưng sẽ chồng phase sau nữa → server giữ ngày hẹn (OQ-08). */
  keptScheduledStart: boolean;
  overlapsPhaseName: string | null;
}

/** @ADR-f06a-phat-hanh-vong-doi-011: 200 của POST /api/admin/phases/{id}/end. */
export interface EndPhaseResult {
  /** Phase vừa kết thúc (version mới). */
  phase: PhaseDetail;
  next: EndPhaseNext | null;
}

/** NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ Việt Nam (UTC+7 cố định), không theo múi giờ của máy. */
export function vietnamTodayIso(now: number = Date.now()): string {
  return new Date(now + 7 * 60 * 60 * 1000).toISOString().slice(0, 10);
}

/**
 * @ADR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-030 @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033:
 * câu trạng thái trên màn Soạn (*suy ra*); Nháp → null.
 */
export function phaseStatusNotice(p: { status: PhaseStatus; startDate: string; endedOn?: string | null; pausedSince?: string | null; currentVersion?: PhaseVersionMeta | null }): string | null {
  switch (p.status) {
    case 'Scheduled':
      return `Phase đã lên lịch, bắt đầu ${formatDateOnly(p.startDate)}. Thay đổi được lưu ngay, phase vẫn đã lên lịch.`;
    case 'Running':
      // @ADR-f06b-phien-ban-giao-an-007: chỉnh phase đang chạy bằng phiên bản (F06a: chỉ xem)
      return p.currentVersion
        ? `Phase đang chạy, đang áp dụng Bản ${p.currentVersion.number} từ ${formatDayMonth(p.currentVersion.effectiveDate)}. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.`
        : 'Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.';
    case 'Paused':
      // @BR-f10-chuyen-phase-015: phase tạm dừng chỉ xem (không phiên bản)
      return p.pausedSince ? `Phase đang tạm dừng từ ${formatDateOnly(p.pausedSince)}. Chỉ xem được.` : 'Phase đang tạm dừng. Chỉ xem được.';
    case 'Ended':
      return p.endedOn ? `Phase đã kết thúc ngày ${formatDateOnly(p.endedOn)}. Chỉ xem được.` : 'Phase đã kết thúc. Chỉ xem được.';
    default:
      return null;
  }
}

/** @ADR-f06b-phien-ban-giao-an-007: bản đang áp dụng của phase Đang chạy / Kết thúc. */
export interface PhaseVersionMeta {
  number: number;
  effectiveDate: string;
}

/** @BR-f06b-phien-ban-giao-an-012 @BR-f06b-phien-ban-giao-an-013: bản chờ — web sửa / huỷ. */
export interface PendingVersionMeta extends PhaseVersionMeta {
  id: string;
  reason: string;
}

export type PhaseVersionStatus = 'pending' | 'applied' | 'superseded' | 'cancelled' | 'notApplied';

/** GET /api/admin/phases/{id}/versions — một dòng (mới → cũ); `createdAt` ISO có offset +07:00. */
export interface PhaseVersionItem {
  id: string;
  number: number;
  effectiveDate: string;
  reason: string;
  changes: string[];
  status: PhaseVersionStatus;
  createdBy: string;
  createdAt: string;
}

/** GET …/versions/{versionId}: meta + nội dung bản chụp (cùng dạng PhaseDetail — editor nạp bản chờ). */
export interface PhaseVersionDetail {
  version: PhaseVersionItem;
  phase: PhaseDetail;
}

/** POST …/versions và PUT …/versions/{versionId}: `content` = thân lưu như Lưu nháp. */
export interface PhaseVersionBody {
  version: string;
  effectiveDate: string;
  reason: string;
  content: SavePhaseBody;
}

/** POST …/versions/{versionId}/cancel. */
export interface CancelVersionBody {
  version: string;
}

/**
 * @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010 @ADR-f06b-phien-ban-giao-an-007: ô "Ngày hiệu lực"
 * — min hôm nay, max ngày kết thúc dự kiến, mặc định ngày mai (ngày mai vượt max → hôm nay); phase đã quá ngày kết thúc dự kiến → min = max = hôm nay.
 */
export function effectiveDateRange(today: string, endDate: string): { min: string; max: string; initial: string } {
  if (today > endDate) return { min: today, max: today, initial: today };
  const tomorrow = addDays(today, 1);
  return { min: today, max: endDate, initial: tomorrow > endDate ? today : tomorrow };
}

/** @ADR-f06b-phien-ban-giao-an-007: câu `.msg.ok` sau "Lưu phiên bản" (tech-design §3 UI). */
export function versionSavedNotice(number: number, effectiveDate: string, today: string): string {
  return effectiveDate === today
    ? `Đã lưu Bản ${number}, đang áp dụng từ hôm nay.`
    : `Đã lưu Bản ${number}, hiệu lực từ ${formatDayMonth(effectiveDate)}.`;
}

/** @BR-f06b-phien-ban-giao-an-021: lý do và tóm tắt của Bản 1. */
export const INITIAL_VERSION_REASON = 'Phát hành ban đầu';

/** @ADR-f06b-phien-ban-giao-an-007: chip trạng thái phiên bản (tech-design §3 UI). */
export const PHASE_VERSION_STATUS: Record<PhaseVersionStatus, { label: string; tone: BadgeTone }> = {
  applied: { label: 'Đang áp dụng', tone: 'ok' },
  pending: { label: 'Chờ hiệu lực', tone: 'warn' },
  superseded: { label: 'Đã thay', tone: 'ended' },
  cancelled: { label: 'Đã huỷ', tone: 'paused' },
  notApplied: { label: 'Chưa áp dụng', tone: 'paused' },
};

/** Final review F06b: phase đã Kết thúc — bản đã áp dụng lúc kết thúc không còn "đang" áp dụng, chip nói đúng điều đó. */
export const ENDED_APPLIED_CHIP: { label: string; tone: BadgeTone } = { label: 'Áp dụng đến khi kết thúc', tone: 'ended' };

/** @ADR-f06b-phien-ban-giao-an-007: chip của một phiên bản theo trạng thái phiên bản và trạng thái phase. */
export function versionChip(status: PhaseVersionStatus, phaseStatus: PhaseStatus): { label: string; tone: BadgeTone } {
  return status === 'applied' && phaseStatus === 'Ended' ? ENDED_APPLIED_CHIP : PHASE_VERSION_STATUS[status];
}

/**
 * @ADR-f06b-phien-ban-giao-an-007: câu một dòng phiên bản theo prototype AdPhatHanh — phần sau "Bản {n}" (in đậm riêng):
 * ", hiệu lực {dd/MM}. {thay đổi nối '; '}. Lý do: {lý do}. {người tạo} sửa {dd/MM HH:mm}."; Bản 1: ", hiệu lực {dd/MM}. Phát hành ban đầu, {dd/MM}."
 * `createdAt` là giờ Việt Nam (+07:00) từ server — cắt chuỗi, không đổi múi giờ máy.
 */
export function versionLineRest(v: PhaseVersionItem): string {
  const day = formatDayMonth(v.createdAt.slice(0, 10));
  const from = `, hiệu lực ${formatDayMonth(v.effectiveDate)}.`;
  if (v.reason === INITIAL_VERSION_REASON && v.changes.length === 1 && v.changes[0] === INITIAL_VERSION_REASON) {
    return `${from} Phát hành ban đầu, ${day}.`;
  }
  return `${from} ${v.changes.join('; ')}. Lý do: ${v.reason}. ${v.createdBy} sửa ${day} ${v.createdAt.slice(11, 16)}.`;
}

/**
 * F15 — import giáo án Claude (@ADR-f15-import-giao-an-claude-001 @ADR-f15-import-giao-an-claude-004): quyết định gửi kèm file ở mỗi lần
 * xem trước / tạo. `phases` null = mọi phase (@BR-f15-import-giao-an-claude-006); id null ở ánh xạ = bỏ mọi dòng tên đó; value null = để trống.
 */
export interface PlanImportDecisions {
  phases: number[] | null;
  startDate: string | null;
  exercises: { key: string; exerciseId: string | null }[];
  foods: { key: string; foodId: string | null }[];
  confirmations: { id: string; value: string | null }[];
}

export type ImportIssueKind = 'sets' | 'reps' | 'rir' | 'rest' | 'quantity' | 'type' | 'target' | 'group' | 'note' | 'time';
export type ImportUnmatchedReason = 'missing' | 'hidden' | 'ambiguous' | 'equipment';

export interface ImportExerciseRow {
  id: string;
  fileName: string | null;
  equipment: string | null;
  exerciseId: string | null;
  libraryName: string | null;
  sets: number | null;
  reps: string | null;
  rir: string | null;
  restSeconds: number | null;
  note: string | null;
}

export interface ImportSessionRow {
  id: string;
  name: string | null;
  weekday: number | null;
  type: string | null;
  muscleGroups: string | null;
  exercises: ImportExerciseRow[];
}

export interface ImportMealItemRow {
  id: string;
  fileName: string | null;
  fileQuantity: string | null;
  foodId: string | null;
  libraryName: string | null;
  unit: FoodUnitCode | null;
  quantity: number | null;
}

export interface ImportMealRow {
  name: string | null;
  startTime: string | null;
  endTime: string | null;
  items: ImportMealItemRow[];
}

export interface ImportSupplementRow {
  id: string;
  name: string | null;
  dose: string | null;
  group: SupplementGroupCode | null;
}

/** Một phase trong file; phase chưa chọn có startDate/endDate null. */
export interface ImportPhase {
  index: number;
  name: string | null;
  weeks: number | null;
  sessionsPerWeek: number | null;
  goal: string | null;
  scheduleNote: string | null;
  startDate: string | null;
  endDate: string | null;
  selected: boolean;
  sessions: ImportSessionRow[];
  meals: ImportMealRow[];
  supplements: ImportSupplementRow[];
  targets: { steps: string | null; water: string | null; salt: string | null };
}

/** Tên trong file chưa khớp thư viện (gộp theo khoá). */
export interface ImportUnmatched {
  key: string;
  kind: 'exercise' | 'food';
  fileName: string;
  equipment: string | null;
  reason: ImportUnmatchedReason;
  usages: number;
}

/** Giá trị cần coach xác nhận; `options` null = ô nhập; `unit` = đơn vị thư viện của lượng. */
export interface ImportIssue {
  id: string;
  phase: number;
  where: string;
  kind: ImportIssueKind;
  fileValue: string | null;
  suggestion: string | null;
  options: string[] | null;
  unit: FoodUnitCode | null;
  confirmed: boolean;
}

export interface ImportViolation {
  phase: number;
  field: string;
  code: string;
  message: string;
}

/** POST /api/admin/students/{id}/phase-imports/preview. */
export interface PlanImportPreview {
  fileStartDate: string | null;
  suggestedStartDate: string | null;
  phases: ImportPhase[];
  unmatched: ImportUnmatched[];
  issues: ImportIssue[];
  violations: ImportViolation[];
}

/** POST /api/admin/students/{id}/phase-imports → 201. */
export interface PlanImportCreated {
  phaseIds: string[];
}

/** Lý do tên chưa khớp (*suy ra* — prototype không có màn import). */
export const IMPORT_REASON_LABEL: Record<ImportUnmatchedReason, string> = {
  missing: 'Không có trong thư viện',
  hidden: 'Đang ẩn trong thư viện',
  ambiguous: 'Trùng nhiều mục',
  equipment: 'Thư viện chỉ có dụng cụ khác',
};

export const IMPORT_ISSUE_LABEL: Record<ImportIssueKind, string> = {
  sets: 'Sets',
  reps: 'Reps',
  rir: 'RIR',
  rest: 'Nghỉ',
  quantity: 'Lượng',
  type: 'Kiểu buổi',
  target: 'Chỉ tiêu',
  group: 'Nhóm bổ sung',
  note: 'Ghi chú bài',
  time: 'Giờ ăn',
};
