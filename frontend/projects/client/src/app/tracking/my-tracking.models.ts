/**
 * @ADR-f12-nhat-ky-checkin-009: model web học viên khớp DTO MyTrackingDtos.cs (camelCase). Ngày nghiệp vụ là chuỗi `yyyy-MM-dd`,
 * thời điểm lưu (`savedAt`) là chuỗi ISO có offset.
 */
export type LogStatus = 'NotStarted' | 'Draft' | 'Completed' | 'Skipped';

export interface MyLogSet {
  number: number;
  kg: number | null;
  reps: number;
}

export interface MyPrevious {
  date: string;
  sets: { kg: number | null; reps: number | null }[];
}

/** actualRir: "0" | "1" | "2" | "3" | "4+" | null; coachNote: ghi chú giáo án của bài; note: ghi chú học viên. */
export interface MyLogExercise {
  slot: number;
  exerciseId: string;
  name: string;
  videoUrl: string | null;
  plannedSets: number;
  plannedReps: string;
  plannedRir: string;
  restSeconds: number;
  coachNote: string | null;
  actualRir: string | null;
  note: string | null;
  sets: MyLogSet[];
  volume: number;
  previous: MyPrevious | null;
}

export interface MyLogProgress {
  logged: number;
  total: number;
}

export interface MySessionLog {
  date: string;
  origin: string;
  phaseId: string;
  phaseName: string;
  weekNumber: number | null;
  sessionName: string;
  status: LogStatus;
  progress: MyLogProgress;
  savedAt: string | null;
  canEdit: boolean;
  blockedCode: string | null;
  exercises: MyLogExercise[];
}

/** Trả sau mỗi lệnh ghi nhật ký; exerciseVolume null với lệnh trạng thái. */
export interface MySessionLogSummary {
  status: LogStatus;
  progress: MyLogProgress;
  savedAt: string;
  exerciseVolume: number | null;
}

export interface MyCheckInValues {
  weightKg: number | null;
  steps: number | null;
  sleepHours: number | null;
  trainingAdherence: number | null;
  dietAdherence: number | null;
  waistCm: number | null;
}

export interface MyActualSession {
  name: string;
  status: 'Completed' | 'Draft' | 'Skipped' | 'NotLogged';
}

export interface MyCheckInDay {
  date: string;
  weightKg: number | null;
  steps: number | null;
  sleepHours: number | null;
}

/** metrics: "Weight" | "Steps" | "Sleep" | "Adherence" | "Waist"; actualSession null = ngày nghỉ; recent: 7 ngày tới `date`. */
export interface MyCheckIn {
  date: string;
  weekNumber: number | null;
  values: MyCheckInValues;
  note: string | null;
  savedAt: string | null;
  metrics: string[];
  actualSession: MyActualSession | null;
  recent: MyCheckInDay[];
  canEdit: boolean;
  blockedCode: string | null;
}
