import { describe, expect, it } from 'vitest';
import { MyExercise } from './my-plan.models';
import { ddMM, doseText, firstName, formatNumber, restText, targetText, weekRange, weekdayLong, weekdayShort } from './plan-format';

const exercise = (over: Partial<MyExercise> = {}): MyExercise => ({
  name: 'Incline Chest Press', muscleGroup: 'Ngực', equipment: 'Máy', videoUrl: null, sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9',
  restSeconds: 120, note: null, ...over,
});

describe('plan-format', () => {
  // @ADR-f11-hom-nay-lich-dinh-duong-009: CLAUDE.md ngày dd/MM, tuần dd/MM–dd/MM; prototype HvHomNay "Thứ Hai, 30/11", dải tuần "T2"…"CN"
  it('formats dates and weekdays like the prototype', () => {
    expect(ddMM('2026-11-30')).toBe('30/11');
    expect(weekRange('2026-11-30', '2026-12-06')).toBe('30/11–06/12');
    expect(weekdayLong('2026-11-30')).toBe('Thứ Hai');
    expect(weekdayLong('2026-12-06')).toBe('Chủ nhật');
    expect(weekdayShort('2026-12-01')).toBe('T3');
    expect(weekdayShort('2026-12-06')).toBe('CN');
  });

  // CLAUDE.md: số thập phân dấu phẩy; prototype "2.204 kcal"
  it('formats numbers the Vietnamese way', () => {
    expect(formatNumber(2204)).toBe('2.204');
    expect(formatNumber(166.4)).toBe('166');
    expect(formatNumber(0.3, 1)).toBe('0,3');
  });

  // prototype HvHomNay "Chỉ tiêu 8.000–10.000"; HvDinhDuong "3 lít nước, 5 g muối"
  it('writes targets like the prototype', () => {
    expect(targetText('steps', { kind: 'Range', from: 8000, to: 10000 })).toBe('8.000–10.000');
    expect(targetText('steps', { kind: 'Exact', from: 10000, to: null })).toBe('10.000');
    expect(targetText('water', { kind: 'Exact', from: 3, to: null })).toBe('3 lít');
    expect(targetText('salt', { kind: 'Exact', from: 5, to: null })).toBe('5 g');
    expect(targetText('sleep', { kind: 'AtLeast', from: 7.5, to: null })).toBe('Từ 7,5 giờ');
    expect(targetText('steps', null)).toBe('');
  });

  // tech-design §3 UI HvLich: "3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút"
  it('writes the dose of an exercise', () => {
    expect(doseText(exercise())).toBe('3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút');
    expect(doseText(exercise({ sets: 2, reps: 'AMRAP', rir: '0', restSeconds: 90 }))).toBe('2 sets × AMRAP reps · RIR 0 · nghỉ 90 giây');
    expect(restText(60)).toBe('1 phút');
  });

  it('takes the given name from the full name', () => {
    expect(firstName('Phạm Hoàng Quân')).toBe('Quân');
    expect(firstName('  ')).toBe('');
  });
});
