import { PhaseStatus, TargetModel } from '../plans/plan.models';
export type CoachingStatus = 'Active' | 'Paused' | 'Ended';
export type AccountStatus = 'PendingActivation' | 'Activated';

/** GET /api/admin/students — mỗi dòng có tên, email, trạng thái coaching, trạng thái tài khoản. */
export interface StudentListItem {
  id: string;
  fullName: string;
  email: string;
  coachingStatus: CoachingStatus;
  accountStatus: AccountStatus;
  createdAt: string;
}

export type RegistrationValue = string | null; // PO đổi 2026-12-27: mọi mục là chữ tự do

/** `registration` của API: object phẳng theo mã mục (pack, price, transferDate, weightKg, …). */
export type Registration = Record<string, RegistrationValue>;

export interface StatusChange {
  from: CoachingStatus;
  to: CoachingStatus;
  actor: string;
  at: string;
  reason: string;
}

/** F01-P1: trạng thái tài khoản tính ở server theo giờ hiện tại (@BR-f01-p1-tai-khoan-hoc-vien-026). */
export type AccountState = 'NotSent' | 'Sent' | 'TempPasswordExpired' | 'Activated';
export type AccountEventType = 'CredentialsSent' | 'CredentialsResent' | 'EmailChanged' | 'ResetLinkSent' | 'Activated';

export interface AccountEvent {
  type: AccountEventType;
  at: string;
  fromEmail: string | null;
  toEmail: string | null;
}

/** `account` của StudentDetailDto — không có mật khẩu tạm hay token (@BR-f01-p1-tai-khoan-hoc-vien-025). History mới nhất trước. */
export interface AccountInfo {
  state: AccountState;
  credentialsSentAt: string | null;
  tempPasswordExpiresAt: string | null;
  activatedAt: string | null;
  history: AccountEvent[];
}

/** GET /api/admin/students/{id}. */
export interface StudentDetail {
  id: string;
  coachId: string;
  fullName: string;
  email: string;
  accountStatus: AccountStatus;
  coachingStatus: CoachingStatus;
  createdAt: string;
  registration: Registration;
  missingRequired: string[];
  updatedAt: string | null;
  updatedBy: string | null;
  version: string;
  internalNote: string | null;
  internalNoteUpdatedAt: string | null;
  statusHistory: StatusChange[];
  account: AccountInfo;
  /** F09: hạn review riêng (số ngày sau ngày cuối tuần 0–6 + giờ "HH:mm"); null = hạn mặc định 23:59 ngày cuối tuần. */
  reviewDeadline: ReviewDeadline | null;
}

export interface ReviewDeadline { offsetDays: number; time: string; }

export interface CreateStudentBody {
  fullName: string;
  email: string;
  registration: Registration;
  /** Tùy chọn — server lưu cùng transaction tạo hồ sơ. */
  internalNote?: string;
}

export interface UpdateStudentBody {
  fullName: string;
  registration: Registration;
  version: string;
}

/** POST /api/admin/students/import (ImportResultDto) — chỉ dòng có dữ liệu, `row` = số dòng Excel (tiêu đề = 1). */
export type ImportRowStatus = 'Created' | 'Skipped';

/** `column` = tiêu đề cột trong file (dòng đầu), `reason` = lý do tiếng Việt (@BR-f02-import-excel-023). */
export interface ImportCellError {
  column: string;
  reason: string;
}

export interface ImportRow {
  row: number;
  email: string | null;
  status: ImportRowStatus;
  studentId: string | null;
  errors: ImportCellError[];
}

/** @BR-f02-import-excel-034: số dòng đã tạo, số dòng bỏ qua, lý do từng dòng. */
export interface ImportResult {
  created: number;
  skipped: number;
  rows: ImportRow[];
}

// ── F08 tiến độ phase + hoạt động gần đây (@ADR-f08-dashboard-tien-do-005, @BR-f08-dashboard-tien-do-028) ─────────────────────

export type MetricCode = 'weight' | 'steps' | 'sleep' | 'trainingAdherence' | 'dietAdherence' | 'waist';

export interface SessionCount { planned: number; completed: number; }

/** `target`: chỉ tiêu bước / ngủ; `targetText`: chỉ tiêu cân nặng nguyên văn; cả hai null = "—". `average` null = không có ngày nào có giá trị. */
export interface ProgressMetric { code: MetricCode; target: TargetModel | null; targetText: string | null; average: number | null; days: number; }

export interface ExerciseVolume { exerciseId: string; name: string; kg: number; }

export interface ProgressWeek {
  number: number;
  from: string;
  to: string;
  partial: boolean;
  daysPassed: number;
  sessions: SessionCount;
  metrics: ProgressMetric[];
  volume: ExerciseVolume[];
  /** BUG-07 @BR-f08-dashboard-tien-do-023: chỉ tiêu buổi tập = số buổi dự kiến của cả tuần (sessions.planned chỉ tính tới hôm qua). */
  sessionsTarget: number;
}

export interface PhaseSummary {
  id: string;
  name: string;
  weeks: number;
  startedWeeks: number;
  daysPassed: number;
  sessions: SessionCount;
  averages: ProgressMetric[];
  volumePerWeek: ExerciseVolume[];
}

export interface ComparisonRow {
  code: MetricCode | 'volume';
  exerciseId: string | null;
  name: string | null;
  previous: number | null;
  current: number | null;
  change: number | null;
  unit: 'kg' | 'steps' | 'hours' | 'cm' | '%' | null;
}

/** GET /api/admin/students/{id}/phases/{phaseId}/progress. */
export interface PhaseProgress {
  phase: { id: string; name: string; status: PhaseStatus; startDate: string; endDate: string; endedOn: string | null; weeks: number };
  weeks: ProgressWeek[];
  summary: PhaseSummary;
  previous: PhaseSummary | null;
  comparison: ComparisonRow[];
}

export type ActivityKind = 'reviewSubmitted' | 'reviewResponded' | 'reviewMoreInfo' | 'checkIn' | 'sessionLogged' | 'phase' | 'account';

/** GET /api/admin/students/{id}/activities — mới nhất trước, `at` theo giờ Việt Nam. */
export interface Activity {
  at: string;
  kind: ActivityKind;
  actor: 'student' | 'coach' | 'system';
  week: number | null;
  date: string | null;
  session: string | null;
  sessionStatus: 'Draft' | 'Completed' | 'Skipped' | null;
  phaseName: string | null;
  action: string | null;
  label: string | null;
  to: string | null;
  accountEvent: AccountEventType | null;
}
