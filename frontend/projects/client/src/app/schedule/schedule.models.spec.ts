import { describe, expect, it } from 'vitest';
import { MyDay } from '../plan/my-plan.models';
import {
  currentWeekOf, dayBadge, dayMeta, dayName, defaultDay, gearLine, initialWeek, moveOptionLabel, movedFromText, phaseLine, restDayText, sessionWhen,
  weekChipLabel,
} from './schedule.models';
import { PHASE, PUSH } from './schedule.fixtures';

const day = (date: string, over: Partial<MyDay> = {}): MyDay => ({ date, isToday: false, isPaused: false, sessions: [], targets: null, ...over });

describe('schedule.models', () => {
  // prototype HvLich: "Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ."
  it('formats the phase line like the prototype', () => {
    expect(phaseLine(PHASE)).toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ.');
    expect(phaseLine({ ...PHASE, goal: null })).toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần.');
    // SA-02 (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te): phase Đã kết thúc → khoảng tới ngày kết thúc thực tế
    expect(phaseLine({ ...PHASE, goal: null, status: 'Ended', endedOn: '2026-12-03' })).toBe('Phase 1: PPL + Upper, 30/11–03/12. 4 buổi mỗi tuần.');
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
    expect(initialWeek(PHASE, '3', '2026-11-30')).toBe(3);
    expect(initialWeek(PHASE, '9', '2026-11-30')).toBe(1);
    expect(initialWeek({ ...PHASE, weekNumber: 2 }, undefined, '2026-11-30')).toBe(2);
    expect(initialWeek({ ...PHASE, weekNumber: null, status: 'Ended' }, undefined, '2026-11-30')).toBe(4);
    expect(initialWeek({ ...PHASE, weekNumber: null }, undefined, '2026-11-30')).toBe(4); // quá hạn (đang chạy, hôm nay sau ngày kết thúc dự kiến)
  });

  // phase Đã kết thúc sớm → mở tuần chứa ngày kết thúc thực tế (không mở tuần trống sau đó); ngày kết thúc ngoài các tuần → kẹp 1…số tuần
  it('opens an ended phase on the week of its actual end date', () => {
    const ended = { ...PHASE, status: 'Ended' as const, weekNumber: null };
    expect(initialWeek({ ...ended, endedOn: '2026-12-10' }, undefined, '2026-11-30')).toBe(2);
    expect(initialWeek({ ...ended, endedOn: '2026-12-07' }, undefined, '2026-11-30')).toBe(2);
    expect(initialWeek({ ...ended, endedOn: '2026-12-06' }, undefined, '2026-11-30')).toBe(1);
    expect(initialWeek({ ...ended, endedOn: '2026-12-10', weekNumber: 4 }, undefined, '2026-11-30')).toBe(2); // hôm nay còn trong tuần 4 nhưng phase đã kết thúc
    expect(initialWeek({ ...ended, endedOn: '2027-01-05' }, undefined, '2026-11-30')).toBe(4);
    expect(initialWeek({ ...ended, endedOn: '2026-11-29' }, undefined, '2026-11-30')).toBe(1);
    // tuần 2 lùi 3 ngày vì tạm dừng → 08/12 vẫn thuộc tuần 1
    expect(initialWeek({ ...ended, endedOn: '2026-12-08', weekStarts: ['2026-11-30', '2026-12-10', '2026-12-17', '2026-12-24'] }, undefined, '2026-11-30')).toBe(1);
    expect(initialWeek({ ...ended, endedOn: '2026-12-10' }, '3', '2026-11-30')).toBe(3); // ?tuan= hợp lệ vẫn ưu tiên
  });

  // @BR-f14-chinh-hanh-vi-nho-005 @ADR-f14-chinh-hanh-vi-nho-004: phase Đang chạy quá hạn mở tuần chứa hôm nay (mốc tuần của server)
  it('opens the week of today for an overdue running phase', () => {
    const overdue = { ...PHASE, weekNumber: null, weekStarts: [...PHASE.weekStarts, '2026-12-28'] };
    expect(initialWeek(overdue, undefined, '2026-12-29')).toBe(5);
    expect(initialWeek(overdue, '5', '2026-12-29')).toBe(5);
    expect(initialWeek(overdue, '6', '2026-12-29')).toBe(5); // ngoài khoảng → mặc định
    expect(currentWeekOf(overdue, '2026-12-29')).toBe(5);
    expect(currentWeekOf(PHASE, '2026-12-01')).toBe(1);
    expect(currentWeekOf(PHASE, '2026-11-29')).toBeNull();
    expect(initialWeek(overdue, '2', '2026-12-29')).toBe(2); // BR-005 ví dụ 2: ?tuan= trong khoảng vẫn ưu tiên
    // @ADR-f14-chinh-hanh-vi-nho-004: tuần hiện tại chỉ khi hôm nay ≤ ngày cuối tuần đó
    expect(currentWeekOf(PHASE, '2026-12-27')).toBe(4);
    expect(currentWeekOf(PHASE, '2026-12-28')).toBeNull();
    expect(currentWeekOf(PHASE, '2027-03-01')).toBeNull();
  });

  // @ADR-f14-chinh-hanh-vi-nho-004: ngày cuối tuần theo mốc tuần của server — tuần bị tạm dừng kéo dài vẫn là tuần hiện tại tới trước mốc tuần sau
  it('ends a week right before the next week start sent by the server', () => {
    // dừng 3 ngày ở tuần 1 (02–04/12) → tuần 2 bắt đầu 10/12; 07–09/12 vẫn thuộc tuần 1
    const stretched = { ...PHASE, weekNumber: null, endDate: '2026-12-30', weekStarts: ['2026-11-30', '2026-12-10', '2026-12-17', '2026-12-24'] };
    expect(currentWeekOf(stretched, '2026-12-08')).toBe(1);
    expect(currentWeekOf(stretched, '2026-12-10')).toBe(2);
    // tuần cuối dự kiến kéo dài tới ngày kết thúc dự kiến (đã cộng ngày dừng)
    expect(currentWeekOf(stretched, '2026-12-30')).toBe(4);
    expect(currentWeekOf(stretched, '2026-12-31')).toBeNull();
    // đang tạm dừng: tuần đang dừng kéo dài tới khi tiếp tục
    const paused = { ...PHASE, status: 'Paused' as const, weekNumber: null, pausedSince: '2026-12-25' };
    expect(currentWeekOf(paused, '2027-01-05')).toBe(4);
  });

  // @BR-f14-chinh-hanh-vi-nho-008: phase Đã kết thúc mở tuần chứa ngày kết thúc, kể cả tuần sau số tuần dự kiến
  it('opens the week of the actual end for an ended phase', () => {
    const ended = { ...PHASE, status: 'Ended' as const, weekNumber: null, endedOn: '2026-12-29', weekStarts: [...PHASE.weekStarts, '2026-12-28'] };
    expect(initialWeek(ended, undefined, '2026-12-30')).toBe(5);
  });
});
