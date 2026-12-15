/** F09 AD06 — khớp AdminReviewDtos.cs / WeekReportDto.cs (camelCase). */
export type ReviewStatus = 'NotSubmitted' | 'Submitted' | 'Viewed' | 'NeedsMoreInfo' | 'Responded';
export type LinkMark = 'Unchecked' | 'Ok' | 'NoAccess';
export interface WeekSet { kg: number | null; reps: number | null; }
export interface WeekMetric { metric: 'Weight' | 'Steps' | 'Sleep' | 'TrainingAdherence' | 'DietAdherence' | 'Waist'; average: number | null; days: number; dayCount: number;
  targetFrom: number | null; targetTo: number | null; targetText: string | null; previous: number | null; change: number | null; }
export interface WeekDay { date: string; session: { name: string; status: string; logged: number | null; total: number | null } | null;
  weightKg: number | null; steps: number | null; sleepHours: number | null; trainingAdherence: number | null; dietAdherence: number | null; }
export interface WeekExerciseRow { exerciseId: string; name: string; previousSets: WeekSet[] | null; sets: WeekSet[] | null;
  previousVolume: number | null; volume: number | null; changePercent: number | null; }
export interface WeekReport { schemaVersion: number; sessions: { completed: number; planned: number; notCompleted: { date: string; name: string; status: string }[] };
  metrics: WeekMetric[]; stress: number | null; previousStress: number | null; hasPrevious: boolean; days: WeekDay[]; exercises: WeekExerciseRow[]; }
export interface AdminReviewWeek { phaseId: string; phaseName: string; week: number; weekCount: number; from: string; to: string; status: ReviewStatus;
  late: boolean; latestNumber: number; submittedAt: string | null; }
export interface AdminReview {
  /** phaseNumber: số thứ tự phase theo ngày bắt đầu, không tính Nháp (như trang Tiến độ) — dòng phụ "Phase {n}: {tên}". */
  student: { id: string; fullName: string }; phaseId: string; phaseNumber: number; phaseName: string; week: number; weekCount: number; from: string; to: string;
  deadline: string; late: boolean; status: ReviewStatus; latestNumber: number; number: number; submittedAt: string;
  versions: { number: number; submittedAt: string }[]; stress: number | null; note: string | null;
  links: { key: string; label: string; url: string; mark: LinkMark }[]; report: WeekReport | null; exercises: { exerciseId: string; name: string }[];
  response: { weekComment: string | null; exercises: { exerciseId: string; name: string; comment: string }[]; internalNote: string | null; at: string; by: string } | null;
  moreInfo: { items: string[]; at: string; by: string } | null; suggestions: string[];
  /** BUG-04: ngày đầu tuần n+1 khi phase nhận được phiên bản hiệu lực từ ngày đó; null = ẩn "Cập nhật giáo án từ tuần n+1". */
  planUpdateFrom: string | null;
}
export interface RespondBody { number: number; weekComment: string | null; exercises: { exerciseId: string; comment: string }[]; internalNote: string | null; }
