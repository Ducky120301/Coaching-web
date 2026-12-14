import { describe, expect, it } from 'vitest';
import { dayLabel, decimal, fixed, metricRow, pickEntry, sessionCell, setsText, thousand, weekRange } from './review-format';

describe('review-format', () => {
  it('định dạng số và ngày theo prototype', () => {
    expect(decimal(72.4, 1)).toBe('72,4');
    expect(decimal(10, 0)).toBe('10');
    expect(decimal(0.3)).toBe('0,3');
    expect(fixed(7)).toBe('7,0');
    expect(thousand(10840)).toBe('10.840');
    expect(weekRange('2026-11-17', '2026-11-23')).toBe('17–23/11');
    expect(dayLabel('2026-11-17')).toBe('T3 17/11');
    expect(dayLabel('2026-11-22')).toBe('CN 22/11');
  });

  it('set của bài: "24 kg × 10, 9, 8"', () => {
    expect(setsText([{ kg: 24, reps: 10 }, { kg: 24, reps: 9 }, { kg: 24, reps: 8 }])).toBe('24 kg × 10, 9, 8');
    expect(setsText([{ kg: null, reps: 15 }])).toBe('15 reps');
  });

  it('dòng chỉ số: bước đạt chỉ tiêu tối thiểu → chấm ok; cân không chấm (BR-f08-dashboard-tien-do-024)', () => {
    expect(metricRow({ metric: 'Steps', average: 10840, days: 6, dayCount: 7, targetFrom: 10000, targetTo: 12000, targetText: null, previous: 9620, change: 1220 }))
      .toEqual({ label: 'Bước trung bình', goal: '10.000–12.000', now: '10.840 (6/7 ngày)', before: '9.620', dot: 'ok' });
    expect(metricRow({ metric: 'Weight', average: 72.4, days: 7, dayCount: 7, targetFrom: null, targetTo: null, targetText: 'Giảm 0,2–0,4 kg/tuần', previous: 72.7, change: -0.3 }).dot)
      .toBe('none');
  });

  it('ô buổi theo ngày', () => {
    expect(sessionCell({ date: '2026-11-22', session: { name: 'Push 2', status: 'Draft', logged: 3, total: 5 } } as never)).toEqual({ text: 'Push 2, 3/5 bài', tone: 'warn' });
    expect(sessionCell({ date: '2026-11-20', session: null } as never)).toEqual({ text: 'Nghỉ', tone: 'faint' });
  });

  it('review cần mở: Đã nộp sớm nhất, không có thì mới nhất có bản', () => {
    const w = (week: number, status: string, at: string | null) => ({ phaseId: 'p', week, status, submittedAt: at }) as never;
    expect(pickEntry([w(3, 'Submitted', '2026-11-30T01:00:00Z'), w(2, 'Submitted', '2026-11-23T00:30:00Z')])).toEqual({ phaseId: 'p', week: 2 });
    expect(pickEntry([w(3, 'NotSubmitted', null), w(2, 'Responded', '2026-11-23T00:30:00Z')])).toEqual({ phaseId: 'p', week: 2 });
    expect(pickEntry([w(1, 'NotSubmitted', null)])).toBeNull();
  });
});
