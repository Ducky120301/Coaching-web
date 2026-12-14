/**
 * @ADR-f11-hom-nay-lich-dinh-duong-007: kiểu TS khớp DTO học viên (`Coaching.Application.Client.MyPlanDtos`, camelCase). Ngày là chuỗi `yyyy-MM-dd`.
 * Không có trường ghi chú nội bộ của coach (NFR-f11-hom-nay-lich-dinh-duong-002) — server không trả. Enum C# (Status, Kind, Unit, Group, Schedule) server gửi
 * dạng chuỗi bằng `ToString()` — union dưới đây đúng các giá trị đó. Số `decimal` của API là `number`.
 */
export type MyPhaseStatus = 'Scheduled' | 'Running' | 'Paused' | 'Ended';
export type MyTargetKind = 'Exact' | 'Range' | 'AtLeast';

export interface MyTarget {
  kind: MyTargetKind;
  from: number;
  to: number | null;
}

export interface MyTargets {
  steps: MyTarget | null;
  sleep: MyTarget | null;
  water: MyTarget | null;
  salt: MyTarget | null;
}

export interface MyPhase {
  id: string;
  name: string;
  status: MyPhaseStatus;
  startDate: string;
  /** Ngày kết thúc dự kiến (đã cộng ngày tạm dừng). */
  endDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  /** Ghi chú lịch tuần — "Lời dặn của coach". */
  scheduleNote: string | null;
  pausedSince: string | null;
  endedOn: string | null;
  /** null khi hôm nay ngoài phase hoặc đã qua ngày kết thúc dự kiến. */
  weekNumber: number | null;
  /** Ngày bắt đầu từng tuần theo PhaseTimeline (đã lùi theo ngày tạm dừng); phần tử n-1 = tuần n. */
  weekStarts: string[];
}

export interface MyUpcoming {
  name: string;
  startDate: string;
  /** Ngày hẹn đã tới nhưng phase hiện tại chưa kết thúc. */
  waitsForCurrent: boolean;
}

/** @BR-f12-nhat-ky-checkin-043: trạng thái nhật ký của ngày/buổi; null = chưa có nhật ký. */
export type MyLogStatus = 'Draft' | 'Completed' | 'Skipped';

export interface MyStripDay {
  date: string;
  sessionName: string | null;
  isToday: boolean;
  isPaused: boolean;
  logStatus: MyLogStatus | null;
}

export interface MyWeekStrip {
  number: number;
  start: string;
  end: string;
  days: MyStripDay[];
}

export interface MyExercise {
  name: string;
  muscleGroup: string;
  equipment: string;
  videoUrl: string | null;
  sets: number;
  /** Mã API "8-10" / "AMRAP". */
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
  note: string | null;
}

export interface MySession {
  name: string;
  date: string;
  /** Ngày gốc trước khi dời (= date khi chưa dời). */
  origin: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  exercises: MyExercise[];
  canMove: boolean;
  moveTargets: string[];
  logStatus: MyLogStatus | null;
}

export interface MyMenuSummary {
  kcal: number;
  protein: number;
}

export interface MyNextSession {
  name: string;
  date: string;
}

export interface MyToday {
  today: string;
  greetingName: string;
  phase: MyPhase | null;
  upcoming: MyUpcoming | null;
  week: MyWeekStrip | null;
  session: MySession | null;
  targets: MyTargets | null;
  menu: MyMenuSummary | null;
  nextSession: MyNextSession | null;
  todos: MyTodos;
  steps: MySteps;
}

/** @BR-f12-nhat-ky-checkin-040: việc nhật ký còn thiếu hôm nay; logged / total = số bài đã ghi / số bài của buổi. */
export interface MyLogTodo {
  sessionName: string;
  date: string;
  status: 'NotStarted' | 'Draft';
  logged: number;
  total: number;
}

/** @BR-f12-nhat-ky-checkin-040 @BR-f12-nhat-ky-checkin-041: log null = không còn việc nhật ký; checkIn true = hôm nay chưa check-in. */
export interface MyTodos {
  log: MyLogTodo | null;
  checkIn: boolean;
}

/** @BR-f12-nhat-ky-checkin-042: today = số bước check-in hôm nay (0 nếu chưa); min / remaining / percent null khi không có chỉ tiêu bước. */
export interface MySteps {
  today: number;
  min: number | null;
  remaining: number | null;
  percent: number | null;
}

export interface MyDay {
  date: string;
  isToday: boolean;
  isPaused: boolean;
  sessions: MySession[];
  /** @BR-f14-chinh-hanh-vi-nho-010: chỉ tiêu của phiên bản ngày đó; ngày tạm dừng → null. */
  targets: MyTargets | null;
}

export interface MyWeek {
  phase: MyPhase;
  number: number;
  start: string;
  end: string;
  days: MyDay[];
}

export type MyFoodUnit = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';
export type MySupplementGroup = 'PreWorkout' | 'PostWorkout' | 'Vitamin' | 'Micronutrient';
export type MySupplementSchedule = 'TrainingDays' | 'EveryDay';

export interface MyMacro {
  kcal: number;
  carb: number;
  fat: number;
  protein: number;
}

export interface MyMealItem {
  name: string;
  quantity: number;
  unit: MyFoodUnit;
  countsMacro: boolean;
}

export interface MyMeal {
  name: string;
  /** TimeOnly của API — chuỗi "HH:mm:ss". */
  startTime: string | null;
  endTime: string | null;
  totals: MyMacro;
  items: MyMealItem[];
}

export interface MySupplement {
  name: string;
  dose: string | null;
  group: MySupplementGroup;
  schedule: MySupplementSchedule;
  timing: string | null;
}

export interface MyNutritionPhase {
  id: string;
  name: string;
  status: MyPhaseStatus;
}

export interface MyNutrition {
  phase: MyNutritionPhase | null;
  effectiveFrom: string | null;
  water: MyTarget | null;
  salt: MyTarget | null;
  /** null khi thực đơn trống (BR-f11-hom-nay-lich-dinh-duong-022). */
  totals: MyMacro | null;
  meals: MyMeal[];
  supplements: MySupplement[];
}
