import { describe, expect, it } from 'vitest';
import { MyProgressPhase } from './my-progress.models';
import { barHeights, editedLine, formatValue, milestoneDate, phaseChip, phaseLine, programLine, weekLabel } from './progress-format';

const base: MyProgressPhase = {
  number: 2, name: 'Accumulation 2', stage: 'Running', start: '2026-11-10', end: '2026-12-07', weeks: 4, week: 2,
  overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: true,
};

// @BR-f13-tien-do-hoc-vien-001 @BR-f13-tien-do-hoc-vien-004 @BR-f13-tien-do-hoc-vien-005 @BR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-007 @BR-f13-tien-do-hoc-vien-008: câu chữ prototype HvTienDo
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

// @ADR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-015: định dạng vi-VN + chiều cao cột 15 + (v − min)/(max − min) × 70 %
describe('progress-format (biểu đồ)', () => {
  it('định dạng số', () => {
    expect(formatValue('weight', 73.8)).toBe('73,8');
    expect(formatValue('sleep', 7)).toBe('7,0');
    expect(formatValue('steps', 9297)).toBe('9.297');
    expect(formatValue('weight', null)).toBe('–');
  });
  it('chiều cao cột', () => {
    expect(barHeights([72, null, 74, 73])).toEqual([15, null, 85, 50]);
    expect(barHeights([7, 7])).toEqual([50, 50]);
  });
  it('nhãn tuần', () => expect(weekLabel({ phaseNumber: 2, week: 2, weight: null, steps: null, sleep: null })).toBe('P2 T2'));
});

// @BR-f13-tien-do-hoc-vien-017 @BR-f13-tien-do-hoc-vien-019: "Hiệu lực từ dd/MM", "Coach sửa dd/MM."
describe('progress-format (mốc)', () => {
  it('ngày hiệu lực và ngày sửa', () => {
    expect(milestoneDate('2026-11-24')).toBe('Hiệu lực từ 24/11');
    expect(editedLine('2026-11-23')).toBe('Coach sửa 23/11.');
  });
});
