import { describe, expect, it } from 'vitest';
import {
  PhaseHistoryItem, PhaseResult, PhaseSummaryView, conclusionEditText, historyText, nextPhaseText, resultEnd, resultStart, resultTarget, shiftText, summaryBadge, summaryLead,
} from './phase-summary.models';

const base: PhaseSummaryView = {
  id: 'p2', studentId: 's1', studentName: 'Đỗ Khánh Linh', coachingStatus: 'Active', name: 'Phase 2', status: 'Running', version: 'v1',
  today: '2026-11-23', startDate: '2026-10-29', endDate: '2026-11-26', weeks: 4, weekOf: 4, pausedSince: null, endedOn: null, results: [],
  conclusion: null, nextPhaseNote: null, nextPhase: null, history: [],
};

const row = (over: Partial<PhaseResult>): PhaseResult => ({
  metric: 'weight', target: null, targetText: null, start: null, end: null, planned: null, completed: null, verdict: 'NoData', ...over,
});

const history = (over: Partial<PhaseHistoryItem>): PhaseHistoryItem => ({
  occurredAt: '2026-10-28T17:00:00+00:00', action: 'phase.activated', from: 'Scheduled', to: 'Running', actorName: 'Hệ thống', bySystem: true,
  reason: null, versionNumber: null, effectiveDate: null, label: null, weeksAdded: null, previousEnd: null, newEnd: null, pausedDays: null,
  previousStart: null, newStart: null, ...over,
});

describe('phase-summary.models', () => {
  // prototype AdChuyenPhase: "Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày." + "Đang chạy, tuần 4/4"
  it('formats the header line and badge like the prototype', () => {
    expect(summaryLead(base)).toBe('Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày.');
    expect(summaryBadge(base)).toEqual({ text: 'Đang chạy, tuần 4/4', tone: 'ok' });
  });

  // *(suy ra)*: quá hạn, tạm dừng, đã kết thúc
  it('formats overdue, paused and ended phases', () => {
    expect(summaryLead({ ...base, today: '2026-11-28' })).toBe('Đỗ Khánh Linh, 29/10–26/11. Quá hạn 2 ngày.');
    expect(summaryLead({ ...base, status: 'Paused', pausedSince: '2026-11-20', weekOf: 4 })).toBe('Đỗ Khánh Linh, 29/10–26/11. Tạm dừng từ 20/11.');
    expect(summaryBadge({ ...base, status: 'Paused' })).toEqual({ text: 'Tạm dừng, tuần 4/4', tone: 'paused' });
    expect(summaryLead({ ...base, status: 'Ended', endedOn: '2026-11-25', weekOf: null })).toBe('Đỗ Khánh Linh, 29/10–25/11. Đã kết thúc 25/11.');
    expect(summaryBadge({ ...base, status: 'Ended', weekOf: null })).toEqual({ text: 'Đã kết thúc', tone: 'ended' });
  });

  // prototype: "Cân nặng TB | Giảm 0,5–1 kg | 58,4 kg | 57,6 kg", "Bước TB | 10.000 | 9.200 | 10.400", "Buổi hoàn thành | 20 buổi | | 19/20"
  it('formats result cells like the prototype', () => {
    const weight = row({ targetText: 'Giảm 0,5–1 kg', start: 58.4, end: 57.6 });
    const steps = row({ metric: 'steps', target: { kind: 'Exact', from: 10000, to: null }, start: 9200, end: 10400 });
    const sessions = row({ metric: 'sessions', planned: 20, completed: 19 });

    expect([resultTarget(weight), resultStart(weight), resultEnd(weight)]).toEqual(['Giảm 0,5–1 kg', '58,4 kg', '57,6 kg']);
    expect([resultTarget(steps), resultStart(steps), resultEnd(steps)]).toEqual(['10.000', '9.200', '10.400']);
    expect([resultTarget(sessions), resultStart(sessions), resultEnd(sessions)]).toEqual(['20 buổi', '', '19/20']);
    expect(resultStart(row({ metric: 'sleep' }))).toBe('—');
  });

  // prototype: "Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần."
  it('describes the next phase like the prototype', () => {
    expect(nextPhaseText({ id: 'p3', name: 'Phase 3', status: 'Scheduled', startDate: '2026-11-27', weeks: 6, sessionsPerWeek: 4 }))
      .toBe('Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần.');
  });

  // prototype: "29/10 00:00 Đang chạy", "27/10 15:20 Đã lên lịch, coach phát hành"; F10 *(suy ra)*
  it('writes one history line per row', () => {
    expect(historyText(history({}))).toBe('29/10 00:00 Đang chạy · Hệ thống');
    expect(historyText(history({ occurredAt: '2026-10-27T08:20:00+00:00', action: 'phase.published', from: 'Draft', to: 'Scheduled' })))
      .toBe('27/10 15:20 Đã lên lịch, coach phát hành · Hệ thống');
    expect(historyText(history({ action: 'phase.extended', from: null, to: null, weeksAdded: 1, previousEnd: '2026-12-07', newEnd: '2026-12-14', reason: 'Chấn thương nhẹ' })))
      .toBe('29/10 00:00 Gia hạn 1 tuần, kết thúc 07/12 → 14/12, lý do: Chấn thương nhẹ · Hệ thống');
    expect(historyText(history({ action: 'phase.resumed', from: 'Paused', to: 'Running', pausedDays: 5, newEnd: '2026-12-12' })))
      .toBe('29/10 00:00 Đang chạy lại sau 5 ngày tạm dừng, kết thúc 12/12 · Hệ thống');
    expect(historyText(history({ action: 'phase.shifted', from: null, to: null, previousStart: '2026-12-08', newStart: '2026-12-15' })))
      .toBe('29/10 00:00 Lùi ngày bắt đầu 08/12 → 15/12 · Hệ thống');
    // @BR-f10-chuyen-phase-029: người thực hiện
    expect(historyText(history({ action: 'phase.paused', to: 'Paused', bySystem: false, actorName: 'Coach Duo' }))).toBe('29/10 00:00 Tạm dừng · Coach Duo');
  });

  // PhaseDetailDto trả UTC (+00:00), PUT trả giờ Việt Nam (+07:00): cả hai ra giờ Việt Nam
  it('formats the last conclusion edit in Vietnam time', () => {
    expect(conclusionEditText({ conclusion: 'x', updatedAt: '2026-12-10T01:30:00+00:00', updatedBy: 'Coach' })).toBe('Sửa lần cuối 10/12 08:30 · Coach');
    expect(conclusionEditText({ conclusion: 'x', updatedAt: '2026-12-10T08:30:00+07:00', updatedBy: 'Coach' })).toBe('Sửa lần cuối 10/12 08:30 · Coach');
    expect(conclusionEditText({ conclusion: 'x', updatedAt: null, updatedBy: null })).toBeNull();
    expect(conclusionEditText(null)).toBeNull();
  });
  // prototype: "Kết thúc 03/12. Phase 3 dời sang 04/12."
  it('describes each shifted phase like the prototype', () => {
    expect(shiftText([{ phaseId: 'p3', name: 'Phase 3', previousStart: '2026-11-27', newStart: '2026-12-04' }])).toBe(' Phase 3 dời sang 04/12.');
    expect(shiftText([])).toBe('');
  });
});
