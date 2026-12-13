import { describe, expect, it } from 'vitest';
import {
  DEFAULT_CHECKIN_METRICS, EMPTY_MENU, EMPTY_TARGETS, PHASE_VERSION_STATUS, versionChip, PhaseDetail, PhaseVersionItem, SESSION_TYPES, WEEKDAY_LABELS, addDays, defaultMuscles, effectiveDateRange, formatDateRange, formatDayMonth, phaseEndDate, phaseStatusNotice, toSaveBody, todayIso, versionLineRest, versionSavedNotice, vietnamTodayIso, weekdayName,
} from './plan.models';
import { SUPPLEMENT_GROUPS } from './plan.models';

describe('plan dates', () => {
  it('formats DateOnly as dd/MM and a range with an en dash', () => {
    expect(formatDayMonth('2026-11-30')).toBe('30/11');
    expect(formatDateRange('2026-11-30', '2026-12-27')).toBe('30/11–27/12');
  });

  // @BR-f05a-phase-buoi-tap-007: hiển thị ngày kết thúc trước khi lưu = bắt đầu + 7×số tuần − 1
  it('computes the end date across months and years', () => {
    expect(phaseEndDate('2026-11-30', 4)).toBe('2026-12-27');
    expect(phaseEndDate('2026-12-28', 1)).toBe('2027-01-03');
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02');
  });

  it('gives today as yyyy-MM-dd in local time', () => {
    expect(todayIso(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05');
  });
});

describe('session types', () => {
  // @BR-f05a-phase-buoi-tap-018: 13 kiểu buổi; nhóm cơ gợi ý theo STYPES của prototype
  it('lists the 13 codes in prototype order with their default muscles', () => {
    expect(SESSION_TYPES.map((t) => t.code)).toEqual([
      'PUSH', 'PULL', 'LEGS', 'UPPER', 'LOWER', 'FULL BODY', 'POS', 'ANT', 'ARMS', 'CHEST + BACK', 'SHOULDERS + ARMS', 'GLUTES', 'QUADS',
    ]);
    expect(defaultMuscles('LEGS')).toBe('Đùi trước + Đùi sau + Mông + Bắp chân');
    expect(defaultMuscles('SHOULDERS + ARMS')).toBe('Vai + Tay');
    expect(defaultMuscles('')).toBeNull();
  });

  it('labels weekdays Monday first like the prototype', () => {
    expect(WEEKDAY_LABELS).toEqual(['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'Chủ nhật']);
  });
});

describe('toSaveBody', () => {
  it('turns a phase into a full PUT body, keeping ids and sending RIR only', () => {
    const detail: PhaseDetail = {
      id: 'p1', studentId: 's1', name: 'PPL', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 3,
      goal: null, scheduleNote: 'Nghỉ CN', status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=', originalMenu: null, supplements: [], targets: EMPTY_TARGETS, checkInMetrics: [...DEFAULT_CHECKIN_METRICS], menu: EMPTY_MENU,
      sessions: [{
        id: 'ss1', position: 1, name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực', durationMinutes: 60, note: null, weekday: 0,
        exercises: [{
          id: 'se1', position: 1, exerciseId: 'x1', name: 'Bench', muscleGroup: 'Ngực', equipment: 'Barbell', videoUrl: null,
          sets: 3, reps: '6-8', rir: '1-2', rpe: '8-9', restSeconds: 150, note: 'Chậm',
        }],
      }],
    };

    expect(toSaveBody(detail)).toEqual({
      name: 'PPL', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 3, goal: null, scheduleNote: 'Nghỉ CN', version: 'AAAAAAAAB9E=',
      sessions: [{
        id: 'ss1', name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực', durationMinutes: 60, note: null, weekday: 0,
        exercises: [{ id: 'se1', exerciseId: 'x1', sets: 3, reps: '6-8', rir: '1-2', restSeconds: 150, note: 'Chậm' }],
      }],
    });
  });

  // NFR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-002: body F05a không gửi "meals" → server giữ nguyên thực đơn
  it('leaves the menu out of the PUT body until the menu editor sends it', () => {
    const detail: PhaseDetail = {
      id: 'p1', studentId: 's1', name: 'PPL', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 3,
      goal: null, scheduleNote: null, status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=', originalMenu: null, supplements: [], targets: EMPTY_TARGETS, checkInMetrics: [...DEFAULT_CHECKIN_METRICS], sessions: [],
      menu: { meals: [{ id: 'm1', name: 'Bữa sáng', startTime: '07:00', endTime: '08:00', items: [] }], totals: EMPTY_MENU.totals },
    };

    expect('meals' in toSaveBody(detail)).toBe(false);
  });
});

// @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033: 4 nhóm, đúng thứ tự + chữ phụ ngày áp dụng
describe('SUPPLEMENT_GROUPS', () => {
  it('lists the four groups in order with their schedule labels', () => {
    expect(SUPPLEMENT_GROUPS.map((g) => [g.code, g.label, g.scheduleLabel])).toEqual([
      ['PreWorkout', 'Pre-workout', 'Chỉ ngày tập'],
      ['PostWorkout', 'Post-workout', 'Chỉ ngày tập'],
      ['Vitamin', 'Vitamin', 'Hằng ngày'],
      ['Micronutrient', 'Vi chất', 'Hằng ngày'],
    ]);
  });
});

describe('weekdayName', () => {
  // @ADR-f06a-phat-hanh-vong-doi-013: dòng ngày trong khung điện thoại "Thứ Ba, 08/12" (prototype AdPhatHanh)
  it('names the weekday of a DateOnly without timezone drift', () => {
    expect(weekdayName('2026-12-08')).toBe('Thứ Ba');
    expect(weekdayName('2026-12-04')).toBe('Thứ Sáu');
    expect(weekdayName('2026-12-06')).toBe('Chủ nhật');
    expect(weekdayName('2026-12-07')).toBe('Thứ Hai');
  });
});

describe('F06a phase status helpers', () => {
  // NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ Việt Nam — 17:00 UTC ngày 03/12 đã là 00:00 ngày 04/12 ở Việt Nam
  it('gives today in Vietnam time whatever the machine timezone', () => {
    expect(vietnamTodayIso(Date.UTC(2026, 11, 3, 16, 59))).toBe('2026-12-03');
    expect(vietnamTodayIso(Date.UTC(2026, 11, 3, 17, 0))).toBe('2026-12-04');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-030 … 033): câu trạng thái trên màn Soạn
  it('explains what can be edited in each status', () => {
    expect(phaseStatusNotice({ status: 'Draft', startDate: '2026-12-08' })).toBeNull();
    expect(phaseStatusNotice({ status: 'Scheduled', startDate: '2026-12-08' }))
      .toBe('Phase đã lên lịch, bắt đầu 08/12/2026. Thay đổi được lưu ngay, phase vẫn đã lên lịch.');
    expect(phaseStatusNotice({ status: 'Running', startDate: '2026-11-10' }))
      .toBe('Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.');
    // @ADR-f06b-phien-ban-giao-an-007
    expect(phaseStatusNotice({ status: 'Running', startDate: '2026-11-10', currentVersion: { number: 2, effectiveDate: '2026-11-24' } }))
      .toBe('Phase đang chạy, đang áp dụng Bản 2 từ 24/11. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.');
    // @BR-f10-chuyen-phase-015
    expect(phaseStatusNotice({ status: 'Paused', startDate: '2026-11-10', pausedSince: '2026-12-01' }))
      .toBe('Phase đang tạm dừng từ 01/12/2026. Chỉ xem được.');
    expect(phaseStatusNotice({ status: 'Paused', startDate: '2026-11-10' })).toBe('Phase đang tạm dừng. Chỉ xem được.');
    expect(phaseStatusNotice({ status: 'Ended', startDate: '2026-11-10', endedOn: '2026-12-01' }))
      .toBe('Phase đã kết thúc ngày 01/12/2026. Chỉ xem được.');
  });
});

describe('F06b phiên bản giáo án', () => {
  // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010: [hôm nay, kết thúc dự kiến], mặc định ngày mai
  // (ngày mai vượt → hôm nay); phase đã quá ngày kết thúc dự kiến → chỉ hôm nay
  it('bounds the effective date between today and the planned end', () => {
    expect(effectiveDateRange('2026-11-23', '2026-12-07')).toEqual({ min: '2026-11-23', max: '2026-12-07', initial: '2026-11-24' });
    expect(effectiveDateRange('2026-12-07', '2026-12-07')).toEqual({ min: '2026-12-07', max: '2026-12-07', initial: '2026-12-07' });
    expect(effectiveDateRange('2026-12-09', '2026-12-07')).toEqual({ min: '2026-12-09', max: '2026-12-09', initial: '2026-12-09' });
  });

  // @ADR-f06b-phien-ban-giao-an-007: câu thành công sau "Lưu phiên bản"
  it('words the saved line by effective date', () => {
    expect(versionSavedNotice(2, '2026-11-24', '2026-11-23')).toBe('Đã lưu Bản 2, hiệu lực từ 24/11.');
    expect(versionSavedNotice(2, '2026-11-23', '2026-11-23')).toBe('Đã lưu Bản 2, đang áp dụng từ hôm nay.');
  });
});

describe('F06b danh sách phiên bản', () => {
  const item = (overrides: Partial<PhaseVersionItem> = {}): PhaseVersionItem => ({
    id: 'v2', number: 2, effectiveDate: '2026-11-24', reason: 'vai trái mỏi', changes: ['Machine shoulder press: 3 → 4 set', 'Đổi tên phase'],
    status: 'pending', createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-23T10:40:00+07:00', ...overrides,
  });

  // @ADR-f06b-phien-ban-giao-an-007: câu dòng theo prototype AdPhatHanh; Bản 1 "Phát hành ban đầu, dd/MM."
  it('words a version line like the prototype', () => {
    expect(versionLineRest(item()))
      .toBe(', hiệu lực 24/11. Machine shoulder press: 3 → 4 set; Đổi tên phase. Lý do: vai trái mỏi. Coach Duobexiuuu sửa 23/11 10:40.');
    expect(versionLineRest(item({ number: 1, effectiveDate: '2026-11-10', reason: 'Phát hành ban đầu', changes: ['Phát hành ban đầu'],
      createdBy: 'Hệ thống', createdAt: '2026-11-08T09:00:00.1234567+07:00' })))
      .toBe(', hiệu lực 10/11. Phát hành ban đầu, 08/11.');
  });

  // @ADR-f06b-phien-ban-giao-an-007: chip trạng thái (tech-design §3 UI)
  it('labels each version status', () => {
    expect(Object.entries(PHASE_VERSION_STATUS).map(([k, v]) => `${k}:${v.label}:${v.tone}`)).toEqual([
      'applied:Đang áp dụng:ok', 'pending:Chờ hiệu lực:warn', 'superseded:Đã thay:ended', 'cancelled:Đã huỷ:paused',
      'notApplied:Chưa áp dụng:paused',
    ]);
  });

  // Final review F06b (PO 05/12): phase Kết thúc → bản đã áp dụng hiện "Áp dụng đến khi kết thúc"; trạng thái khác giữ nguyên
  it('shows the applied version of an ended phase as applied until the end', () => {
    expect(versionChip('applied', 'Ended')).toEqual({ label: 'Áp dụng đến khi kết thúc', tone: 'ended' });
    expect(versionChip('applied', 'Running')).toEqual({ label: 'Đang áp dụng', tone: 'ok' });
    expect(versionChip('notApplied', 'Ended')).toEqual({ label: 'Chưa áp dụng', tone: 'paused' });
    expect(versionChip('superseded', 'Ended')).toEqual({ label: 'Đã thay', tone: 'ended' });
  });
});
