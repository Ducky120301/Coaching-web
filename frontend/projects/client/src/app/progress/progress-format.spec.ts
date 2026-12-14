import { describe, expect, it } from 'vitest';
import { MyProgressPhase } from './my-progress.models';
import { phaseChip, phaseLine, programLine } from './progress-format';

const base: MyProgressPhase = {
  number: 2, name: 'Accumulation 2', stage: 'Running', start: '2026-11-10', end: '2026-12-07', weeks: 4, week: 2,
  overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: true,
};

// @BR-f13-tien-do-hoc-vien-001 @BR-f13-tien-do-hoc-vien-004 @BR-f13-tien-do-hoc-vien-005 @BR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-007 @BR-f13-tien-do-hoc-vien-008: câu chữ prototype HvTienDo
// @ADR-f13-tien-do-hoc-vien-006
describe('progress-format (HvTienDo thẻ phase)', () => {
  it('dòng chương trình', () => expect(programLine('2026-10-13')).toBe('Chương trình bắt đầu 13/10/2026.'));
  it('phase đang chạy', () => {
    expect(phaseLine(base)).toBe('Phase 2, 10/11–07/12');
    expect(phaseChip(base)).toEqual({ text: 'Đang chạy, tuần 2/4', tone: 'running' });
  });
  it('phase quá hạn', () => expect(phaseChip({ ...base, week: null, overdueDays: 2 })!.text).toBe('Đang chạy, quá hạn 2 ngày'));
  it('phase tạm dừng', () => expect(phaseChip({ ...base, stage: 'Paused', week: null, pausedSince: '2026-11-20' })).toEqual({ text: 'Tạm dừng từ 20/11', tone: 'paused' }));
  it('phase đã kết thúc', () => {
    const ended = { ...base, number: 1, stage: 'Ended' as const, start: '2026-10-13', end: '2026-11-09', week: null, isCurrent: false };
    expect(phaseLine(ended)).toBe('Phase 1, 13/10–09/11');
    expect(phaseChip(ended)).toEqual({ text: 'Đã kết thúc', tone: 'ended' });
  });
  it('phase đã lên lịch', () => {
    const scheduled = { ...base, number: 3, stage: 'Scheduled' as const, start: '2026-12-08', end: null, week: null, isCurrent: false };
    expect(phaseLine(scheduled)).toBe('Phase 3, từ 08/12');
    expect(phaseLine({ ...scheduled, waitsForNumber: 2 })).toBe('Phase 3, khi phase 2 kết thúc');
    expect(phaseChip(scheduled)).toBeNull();
  });
});
