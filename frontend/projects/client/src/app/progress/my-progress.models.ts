/** GET /api/client/me/progress — @ADR-f13-tien-do-hoc-vien-005: không lý do / người sửa / số bản phiên bản. Ngày `yyyy-MM-dd`. */
export type PhaseStage = 'Ended' | 'Running' | 'Paused' | 'Scheduled';

export interface MyProgressPhase {
  number: number;
  name: string;
  stage: PhaseStage;
  start: string;
  end: string | null;
  weeks: number;
  week: number | null;
  overdueDays: number | null;
  pausedSince: string | null;
  waitsForNumber: number | null;
  isCurrent: boolean;
}

export type TrendMetric = 'weight' | 'steps' | 'sleep';

export interface MyTrendWeek {
  phaseNumber: number;
  week: number;
  weight: number | null;
  steps: number | null;
  sleep: number | null;
}

export interface MyTrend {
  weeks: MyTrendWeek[];
  remarks: Record<TrendMetric, string | null>;
}

export interface MyMilestone {
  effectiveDate: string;
  kind: 'Published' | 'Changed';
  lines: string[];
  createdOn: string | null;
}

export interface MyProgress {
  today: string;
  programStart: string | null;
  phases: MyProgressPhase[];
  trend: MyTrend;
  milestones: MyMilestone[];
}
