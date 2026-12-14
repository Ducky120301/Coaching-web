import { describe, expect, it } from 'vitest';
import { MyDay, MyPhase, MySession } from '../plan/my-plan.models';
import {
  dayBadge, dayMeta, dayName, defaultDay, gearLine, initialWeek, moveOptionLabel, movedFromText, phaseLine, restDayText, sessionWhen, weekChipLabel,
} from './schedule.models';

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

const day = (date: string, over: Partial<MyDay> = {}): MyDay => ({ date, isToday: false, isPaused: false, sessions: [], ...over });

describe('schedule.models', () => {
  // prototype HvLich: "Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ."
  it('formats the phase line like the prototype', () => {
    expect(phaseLine(PHASE)).toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ.');
    expect(phaseLine({ ...PHASE, goal: null })).toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần.');
  });

  // prototype: "Tuần 1 (30/11), hiện tại", "Tuần 2 (07/12)"
  it('labels week chips with their start date and marks the current week', () => {
    expect(weekChipLabel(PHASE, 1, 1)).toBe('Tuần 1 (30/11), hiện tại');
    expect(weekChipLabel(PHASE, 2, 1)).toBe('Tuần 2 (07/12)');
    // phase từng tạm dừng 3 ngày: tuần 2 lùi theo server (không tự cộng 7 ngày)
    expect(weekChipLabel({ ...PHASE, weekStarts: ['2026-11-30', '2026-12-10', '2026-12-17', '2026-12-24'] }, 2, 1)).toBe('Tuần 2 (10/12)');
  });

  // prototype: nhãn Hôm nay / Chưa tập / Nghỉ; *(suy ra)* Tạm dừng cho ngày dừng (@BR-f11-hom-nay-lich-dinh-duong-007)
  it('derives day badge, name and meta', () => {
    expect(dayBadge(day('2026-11-30', { isToday: true, sessions: [PUSH] }))).toBe('today');
    expect(dayBadge(day('2026-12-01', { sessions: [PUSH] }))).toBe('todo');
    expect(dayBadge(day('2026-12-02'))).toBe('rest');
    expect(dayBadge(day('2026-12-04', { isPaused: true }))).toBe('paused');
    // @BR-f12-nhat-ky-checkin-043 *(suy ra)*: nhãn theo nhật ký — Đã tập / Lưu dở / Bỏ buổi
    expect(dayBadge(day('2026-11-30', { isToday: true, sessions: [{ ...PUSH, logStatus: 'Completed' }] }))).toBe('done');
    expect(dayBadge(day('2026-12-01', { sessions: [{ ...PUSH, logStatus: 'Draft' }] }))).toBe('draft');
    expect(dayBadge(day('2026-12-01', { sessions: [{ ...PUSH, logStatus: 'Skipped' }] }))).toBe('skipped');
    expect(dayName(day('2026-11-30', { sessions: [PUSH] }))).toBe('Push');
    expect(dayName(day('2026-12-02'))).toBe('Nghỉ');
    expect(dayName(day('2026-12-04', { isPaused: true }))).toBe('Tạm dừng');
    expect(dayMeta(day('2026-11-30', { sessions: [PUSH] }))).toBe('3 bài, Ngực + Vai + Tay sau');
    expect(dayMeta(day('2026-12-02'))).toBe('Nghỉ, đi bộ đủ số bước');
  });

  // prototype: "Thứ Hai 30/11, tuần 1", "Ngực + Vai + Tay sau. Dụng cụ: Machine, Cable"
  it('formats the session header lines', () => {
    expect(sessionWhen(PUSH, 1)).toBe('Thứ Hai 30/11, tuần 1');
    expect(gearLine(PUSH)).toBe('Ngực + Vai + Tay sau. Dụng cụ: Machine, Cable');
    expect(gearLine({ ...PUSH, muscleGroups: null })).toBe('Dụng cụ: Machine, Cable');
    expect(movedFromText(PUSH)).toBeNull();
    // @BR-f11-hom-nay-lich-dinh-duong-006 *(suy ra)*: buổi đã dời cho biết ngày gốc
    expect(movedFromText({ ...PUSH, date: '2026-12-02' })).toBe('Dời từ Thứ Hai 30/11');
  });

  // prototype: option "Thứ Tư 02/12 (đang nghỉ)"; ngày nghỉ "Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập."
  it('formats move options and the rest-day text', () => {
    expect(moveOptionLabel('2026-12-02')).toBe('Thứ Tư 02/12 (đang nghỉ)');
    expect(restDayText({ kind: 'Range', from: 8000, to: 10000 }, { kind: 'Exact', from: 3, to: null }))
      .toBe('Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập.');
    expect(restDayText(null, null)).toBe('Ngày nghỉ. Ăn theo thực đơn như ngày tập.');
  });

  it('picks today, else the first training day, as the default day', () => {
    expect(defaultDay([day('2026-11-30', { sessions: [PUSH] }), day('2026-12-01', { isToday: true })])).toBe('2026-12-01');
    expect(defaultDay([day('2026-12-06'), day('2026-12-07', { sessions: [PUSH] })])).toBe('2026-12-07');
    expect(defaultDay([])).toBeNull();
  });

  it('starts on the requested week, else the current week, else the last week (overdue / ended phase)', () => {
    expect(initialWeek(PHASE, '3')).toBe(3);
    expect(initialWeek(PHASE, '9')).toBe(1);
    expect(initialWeek({ ...PHASE, weekNumber: 2 }, undefined)).toBe(2);
    expect(initialWeek({ ...PHASE, weekNumber: null, status: 'Ended' }, undefined)).toBe(4);
    expect(initialWeek({ ...PHASE, weekNumber: null }, undefined)).toBe(4); // quá hạn (đang chạy, hôm nay sau ngày kết thúc dự kiến)
  });

  // phase Đã kết thúc sớm → mở tuần chứa ngày kết thúc thực tế (không mở tuần trống sau đó); ngày kết thúc ngoài các tuần → kẹp 1…số tuần
  it('opens an ended phase on the week of its actual end date', () => {
    const ended = { ...PHASE, status: 'Ended' as const, weekNumber: null };
    expect(initialWeek({ ...ended, endedOn: '2026-12-10' }, undefined)).toBe(2);
    expect(initialWeek({ ...ended, endedOn: '2026-12-07' }, undefined)).toBe(2);
    expect(initialWeek({ ...ended, endedOn: '2026-12-06' }, undefined)).toBe(1);
    expect(initialWeek({ ...ended, endedOn: '2026-12-10', weekNumber: 4 }, undefined)).toBe(2); // hôm nay còn trong tuần 4 nhưng phase đã kết thúc
    expect(initialWeek({ ...ended, endedOn: '2027-01-05' }, undefined)).toBe(4);
    expect(initialWeek({ ...ended, endedOn: '2026-11-29' }, undefined)).toBe(1);
    // tuần 2 lùi 3 ngày vì tạm dừng → 08/12 vẫn thuộc tuần 1
    expect(initialWeek({ ...ended, endedOn: '2026-12-08', weekStarts: ['2026-11-30', '2026-12-10', '2026-12-17', '2026-12-24'] }, undefined)).toBe(1);
    expect(initialWeek({ ...ended, endedOn: '2026-12-10' }, '3')).toBe(3); // ?tuan= hợp lệ vẫn ưu tiên
  });
});
