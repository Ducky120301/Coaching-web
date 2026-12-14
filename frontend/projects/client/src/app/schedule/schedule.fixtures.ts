import { MyPhase, MySession } from '../plan/my-plan.models';

/** Dữ liệu mẫu dùng chung cho test màn Lịch (không đặt trong *.spec.ts để vitest không gom nhầm suite). */
export const PHASE: MyPhase = {
  id: 'p1', name: 'Phase 1: PPL + Upper', status: 'Running', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
  goal: 'Recomp · giảm mỡ, tăng cơ', scheduleNote: 'Nghỉ Thứ 4 và Chủ nhật.', pausedSince: null, endedOn: null, weekNumber: 1,
  weekStarts: ['2026-11-30', '2026-12-07', '2026-12-14', '2026-12-21'],
};

export const PUSH: MySession = {
  name: 'Push', date: '2026-11-30', origin: '2026-11-30', type: null, muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null,
  exercises: [
    { name: 'Incline Chest Press', muscleGroup: 'Ngực', equipment: 'Machine', videoUrl: 'https://youtu.be/a', sets: 3, reps: '8-10', rir: '1-2',
      rpe: '8-9', restSeconds: 120, note: 'Ngồi sát lưng ghế' },
    { name: 'Cable Fly', muscleGroup: 'Ngực', equipment: 'Cable', videoUrl: null, sets: 3, reps: '12-15', rir: '1', rpe: '9', restSeconds: 90,
      note: null },
    { name: 'Chest Press', muscleGroup: 'Ngực', equipment: 'Machine', videoUrl: null, sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9',
      restSeconds: 120, note: null },
  ],
  canMove: true, moveTargets: ['2026-12-02', '2026-12-04'], logStatus: null,
};
