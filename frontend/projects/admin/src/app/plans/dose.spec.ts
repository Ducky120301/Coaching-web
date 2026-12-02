import { describe, expect, it } from 'vitest';
import { displayRange, restLabel, rirFromRpe, rpeFromRir } from './dose';
import { RIR_OPTIONS, RPE_OPTIONS } from './plan.models';

// @BR-f05a-phase-buoi-tap-026: RPE = 10 − RIR cho từng đầu khoảng, giữ thứ tự thấp–cao
describe('rpeFromRir / rirFromRpe', () => {
  it.each([
    ['0', '10'], ['1', '9'], ['2', '8'], ['3', '7'], ['4', '6'],
    ['0-1', '9-10'], ['1-2', '8-9'], ['2-3', '7-8'],
  ])('RIR %s ↔ RPE %s', (rir, rpe) => {
    expect(rpeFromRir(rir)).toBe(rpe);
    expect(rirFromRpe(rpe)).toBe(rir);
  });

  it('maps every RIR option onto an RPE option and back', () => {
    for (const rir of RIR_OPTIONS) {
      expect(RPE_OPTIONS).toContain(rpeFromRir(rir));
      expect(rirFromRpe(rpeFromRir(rir))).toBe(rir);
    }
  });

  it.each(['', 'AMRAP', '1–2'])('returns empty for "%s" (not a hyphen code)', (code) => {
    expect(rpeFromRir(code)).toBe('');
  });
});

describe('displayRange / restLabel', () => {
  it.each([['8-10', '8–10'], ['1-2', '1–2'], ['AMRAP', 'AMRAP'], ['2', '2']])('shows %s as %s', (code, text) => {
    expect(displayRange(code)).toBe(text);
  });

  it('shows rest seconds like the prototype', () => {
    expect(restLabel(120)).toBe('120s');
  });
});
