import { PhaseProgress, ProgressMetric } from '../student.models';

const metric = (code: ProgressMetric['code'], average: number | null, days: number, extra: Partial<ProgressMetric> = {}): ProgressMetric =>
  ({ code, target: null, targetText: null, average, days, ...extra });

/** Phase 2 đang chạy tuần 2/4, phase liền trước Phase 1 (19/20 buổi). */
export const PROGRESS: PhaseProgress = {
  phase: { id: 'p2', name: 'Phase 2', status: 'Running', startDate: '2026-11-10', endDate: '2026-12-07', endedOn: null, weeks: 4 },
  weeks: [
    { number: 1, from: '2026-11-10', to: '2026-11-16', partial: false, daysPassed: 7, sessions: { planned: 5, completed: 5 }, sessionsTarget: 5,
      metrics: [metric('weight', 72.7, 5, { targetText: 'Giảm 0,2–0,4 kg/tuần' }), metric('steps', 9620, 5, { target: { kind: 'Range', from: 10000, to: 12000 } }),
        metric('dietAdherence', 8.2, 5)], volume: [] },
    { number: 2, from: '2026-11-17', to: '2026-11-23', partial: true, daysPassed: 7, sessions: { planned: 5, completed: 4 }, sessionsTarget: 5,
      metrics: [metric('weight', 72.4, 6, { targetText: 'Giảm 0,2–0,4 kg/tuần' }), metric('steps', null, 0, { target: { kind: 'Range', from: 10000, to: 12000 } }),
        metric('dietAdherence', 7.9, 6)], volume: [] },
  ],
  summary: { id: 'p2', name: 'Phase 2', weeks: 4, startedWeeks: 2, daysPassed: 14, sessions: { planned: 10, completed: 9 },
    averages: [metric('weight', 72.6, 11), metric('steps', 10230, 5), metric('dietAdherence', 8, 11)], volumePerWeek: [] },
  previous: { id: 'p1', name: 'Phase 1', weeks: 4, startedWeeks: 4, daysPassed: 28, sessions: { planned: 20, completed: 19 },
    averages: [metric('weight', 73.4, 20), metric('steps', 9400, 20), metric('dietAdherence', 8, 20)], volumePerWeek: [] },
  comparison: [],
};
