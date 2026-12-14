/** Khớp DTO backend `Coaching.Application.Reviews.MyReviewDtos` / `WeekReportDto` (JSON camelCase). Ngày `yyyy-MM-dd`, thời điểm ISO có offset. */
export type MyReviewStatus = 'NotSubmitted' | 'Draft' | 'Submitted' | 'Viewed' | 'NeedsMoreInfo' | 'Responded';

export interface MyWeekMetric {
  metric: string; average: number | null; days: number; dayCount: number; targetFrom: number | null; targetTo: number | null;
  targetText: string | null; previous: number | null; change: number | null;
}
export interface MyWeekDay {
  date: string; session: { name: string; status: string; logged: number | null; total: number | null } | null; weightKg: number | null;
  steps: number | null; sleepHours: number | null; trainingAdherence: number | null; dietAdherence: number | null;
}
export interface MyWeekSet { kg: number | null; reps: number | null }
export interface MyWeekExercise {
  exerciseId: string; name: string; previousSets?: MyWeekSet[] | null; sets?: MyWeekSet[] | null;
  previousVolume: number | null; volume: number | null; changePercent: number | null;
}
export interface MyWeekReport {
  schemaVersion: number;
  sessions: { completed: number; planned: number; notCompleted: { date: string; name: string; status: string }[] };
  metrics: MyWeekMetric[]; stress: number | null; previousStress: number | null; hasPrevious: boolean; days: MyWeekDay[];
  exercises: MyWeekExercise[];
}
export interface MyReviewVideo { exerciseId: string; name: string; url: string }
export interface MyReviewForm { stress: number | null; note: string | null; photoUrl: string | null; videos: MyReviewVideo[] }
export interface MyExerciseComment { name: string; comment: string }
export interface MyReview {
  phaseId: string; phaseName: string; week: number; weekCount: number; from: string; to: string; deadline: string; status: MyReviewStatus; late: boolean;
  latestNumber: number; canEdit: boolean; blockedCode: string | null; report: MyWeekReport | null; form: MyReviewForm; hasDraft: boolean;
  exercises: { exerciseId: string; name: string }[]; moreInfo: { items: string[]; at: string } | null;
  feedback: { weekComment: string | null; exercises: MyExerciseComment[]; at: string } | null;
}
export interface MyReviewWeek {
  phaseId: string; phaseName: string; week: number; from: string; to: string; deadline: string; status: MyReviewStatus; late: boolean;
  submittedAt: string | null; respondedAt: string | null;
}
export interface MyReviewFeedback {
  phaseId: string; phaseName: string; week: number; respondedAt: string; weekComment: string | null; exercises: MyExerciseComment[];
}
export interface MyReviewList { weeks: MyReviewWeek[]; feedback: MyReviewFeedback[] }
/** Khớp `MyPhaseConclusionDto` của GET /api/client/me/phase-conclusions (F10). Ngày `yyyy-MM-dd`. */
export interface MyPhaseConclusion { phaseName: string; startDate: string; endedOn: string; conclusion: string }
/** Thân PUT …/draft; POST …/submissions thêm `basedOn` (số bản mới nhất học viên đang thấy). */
export interface MyReviewBody { stress: number | null; note: string | null; photoUrl: string | null; videos: { exerciseId: string; url: string }[] }

/**
 * Chip trạng thái HV05/HV07. Prototype chỉ có "Nháp" (nền soft) và "Đã nộp" (nền okBg); các câu/tông còn lại *(suy ra)*:
 * Chưa nộp = soft, đã nộp/đã xem/đã phản hồi = ok, Cần bổ sung = warnBg. Nhãn Trễ là chip riêng (BR-f09-review-tuan-008).
 */
export function statusChip(status: MyReviewStatus): { text: string; tone: 'soft' | 'ok' | 'warn' } {
  switch (status) {
    case 'NotSubmitted': return { text: 'Chưa nộp', tone: 'soft' };
    case 'Draft': return { text: 'Nháp', tone: 'soft' };
    case 'Submitted': return { text: 'Đã nộp', tone: 'ok' };
    case 'Viewed': return { text: 'Coach đã xem', tone: 'ok' };
    case 'NeedsMoreInfo': return { text: 'Cần bổ sung', tone: 'warn' };
    default: return { text: 'Đã phản hồi', tone: 'ok' };
  }
}
