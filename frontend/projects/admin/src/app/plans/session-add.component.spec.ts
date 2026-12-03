import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ExerciseListItem } from '../exercises/exercise.models';
import { DEFAULT_CHECKIN_METRICS, EMPTY_MENU, EMPTY_TARGETS, PhaseDetail, SavePhaseBody } from './plan.models';
import { SessionAddComponent, doseLine } from './session-add.component';
import { UNSAVED_CHANGES_PROMPT, unsavedChangesGuard } from './unsaved-changes.guard';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

function phase(overrides: Partial<PhaseDetail> = {}): PhaseDetail {
  return {
    id: 'p1', studentId: 's1', name: 'PPL + Upper', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
    goal: null, scheduleNote: null, status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=', originalMenu: null, supplements: [], targets: EMPTY_TARGETS, checkInMetrics: [...DEFAULT_CHECKIN_METRICS], menu: EMPTY_MENU,
    sessions: [
      { id: 'ss1', position: 0, name: 'Push', type: 'PUSH', muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null, weekday: 0, exercises: [] },
      {
        id: 'ss2', position: 1, name: 'Legs', type: 'LEGS', muscleGroups: null, durationMinutes: null, note: 'Gối phải', weekday: 2,
        exercises: [{
          id: 'x1', position: 0, exerciseId: 'e2', name: 'Hack Squat', muscleGroup: 'Đùi trước', equipment: 'Machine', videoUrl: null,
          sets: 3, reps: '6-8', rir: '1-2', rpe: '8-9', restSeconds: 180, note: 'Chậm 3s',
        }],
      },
    ],
    ...overrides,
  } as PhaseDetail;
}

const LIBRARY: ExerciseListItem[] = [
  { id: 'e2', name: 'Hack Squat', muscleGroup: 'Đùi trước', equipment: 'Machine', hasVideo: true, isHidden: false },
  { id: 'e3', name: 'Leg Extension', muscleGroup: 'Đùi trước', equipment: 'Machine', hasVideo: false, isHidden: false },
  { id: 'e4', name: 'Hip Thrust', muscleGroup: 'Mông', equipment: 'Barbell', hasVideo: false, isHidden: false },
];

describe('SessionAddComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(coachingStatus = 'Active') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(SessionAddComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/admin/phases/p1').flush(phase());
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus });
    http.expectOne('/api/admin/exercises').flush(LIBRARY);
    http.expectOne('/api/admin/exercise-categories').flush({
      muscleGroups: [{ id: 'm1', name: 'Đùi trước' }, { id: 'm2', name: 'Đùi sau' }, { id: 'm3', name: 'Mông' }], equipment: [],
    });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement;
    const dayButton = (dow: string) =>
      [...el.querySelectorAll('button.day')].find((b) => b.querySelector('.dow')?.textContent?.trim() === dow) as HTMLButtonElement;
    const fill = (selector: string, value: string) => {
      const c = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement;
      c.value = value;
      c.dispatchEvent(new Event(c instanceof HTMLSelectElement ? 'change' : 'input'));
      fixture.detectChanges();
    };
    const submit = () => {
      el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      fixture.detectChanges();
    };
    const week = () => [...el.querySelectorAll('.preview li')].map((li) => [...li.querySelectorAll('span')].map((s) => s.textContent?.trim()));
    const text = (selector: string) => el.querySelector(selector)?.textContent?.trim();
    return { fixture, http, el, render, button, dayButton, fill, submit, week, text, page: fixture.componentInstance };
  }

  it('formats a dose line with an en dash', () => {
    expect(doseLine(3, '8-10')).toBe('3 × 8–10');
    expect(doseLine(4, 'AMRAP')).toBe('4 × AMRAP');
  });

  it('shows the current week, picks the first free day and starts with an empty session', async () => {
    const { el, dayButton, week, text } = await setup();

    expect(text('h1')).toBe('Thêm buổi vào lịch tuần');
    expect([...el.querySelectorAll('.crumbs a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')]))
      .toEqual([['Phạm Hoàng Quân', '/hoc-vien/s1'], ['Soạn PPL + Upper', '/hoc-vien/s1/giao-an/p1']]);
    expect(text('.crumbs .here')).toBe('Thêm buổi');
    expect([...el.querySelectorAll('button.day')].map((b) => [b.querySelector('.dow')?.textContent?.trim(), b.querySelector('.now')?.textContent?.trim()]))
      .toEqual([['T2', 'Push'], ['T3', 'Nghỉ'], ['T4', 'Legs'], ['T5', 'Nghỉ'], ['T6', 'Nghỉ'], ['T7', 'Nghỉ'], ['CN', 'Nghỉ']]);
    expect(dayButton('T3').getAttribute('aria-pressed')).toBe('true');
    expect(dayButton('T3').classList).toContain('sel');
    expect(dayButton('T5').classList).toContain('free');
    expect(dayButton('T2').classList).not.toContain('free');
    expect(text('.day-note')).toBe('Ngày đang nghỉ, có thể thêm buổi.');
    expect(el.querySelector('.day-note')?.classList).toContain('ok');
    expect([...el.querySelectorAll('#tg option')].map((o) => o.textContent?.trim())).toEqual(['Khoảng 60 phút', 'Khoảng 45 phút', 'Khoảng 75 phút']);
    expect([...el.querySelectorAll('.chip')].map((c) => c.textContent?.trim())).toEqual(['Đùi trước', 'Đùi sau', 'Mông']);
    expect(text('#h-bt')).toBe('Bài tập trong buổi');
    expect(text('.empty')).toBe('Buổi trống. Chọn bài từ thư viện để bắt đầu.');
    expect(text('#h-week')).toBe('Lịch tuần sau khi thêm');
    expect(week()).toEqual([
      ['T2', 'Push', ''], ['T3', 'Buổi mới', 'Buổi mới'], ['T4', 'Legs', ''], ['T5', 'Nghỉ', ''],
      ['T6', 'Nghỉ', ''], ['T7', 'Nghỉ', ''], ['CN', 'Nghỉ', ''],
    ]);
    expect(el.querySelectorAll('.preview li.new')).toHaveLength(1);
    expect(text('.impact'))
      .toBe('PPL + Upper sẽ có 3 buổi đã xếp ngày mỗi tuần (số buổi mỗi tuần đang đặt: 4). Học viên chỉ thấy thay đổi sau khi phát hành.');
  });

  // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034
  it('adds a named session with library exercises on an occupied day, unplacing the session that was there', async () => {
    const { el, http, render, button, dayButton, fill, submit, week, text, page } = await setup();

    fill('#tb', 'Upper');
    fill('#tg', '75');
    dayButton('T2').click();
    await render();
    expect(text('.day-note')).toBe('Ngày này đã có Push. Thêm buổi sẽ đưa Push về mục chưa xếp ngày.');
    expect(el.querySelector('.day-note')?.classList).toContain('warn');
    expect(week()[0]).toEqual(['T2', 'Upper', 'Thay Push']);
    expect(week()[1]).toEqual(['T3', 'Nghỉ', '']);
    button('Mông').click();
    button('Đùi trước').click();
    await render();
    expect(button('Mông').getAttribute('aria-pressed')).toBe('true');

    button('Chọn từ thư viện').click();
    await render();
    const picker = el.querySelector('select[aria-label="Bài tập từ thư viện"]') as HTMLSelectElement;
    expect([...picker.querySelectorAll('optgroup')].map((g) => g.getAttribute('label'))).toEqual(['Đùi trước', 'Mông']);
    fill('select[aria-label="Bài tập từ thư viện"]', 'e3');
    button('Thêm vào buổi').click();
    http.expectOne('/api/admin/phase-exercise-defaults/e3').flush({
      exerciseId: 'e3', name: 'Leg Extension', muscleGroup: 'Đùi trước', equipment: 'Machine', videoUrl: null,
      sets: 3, reps: '12-15', rir: '0-1', rpe: '9-10', restSeconds: 60,
    });
    await render();
    expect(el.querySelector('.empty')).toBeNull();
    expect([...el.querySelectorAll('.list li span')].map((s) => s.textContent?.trim())).toEqual(['1', 'Leg Extension', '3 × 12–15']);
    fill('#gcb', 'Khởi động 5 phút đạp xe.');
    expect(page.hasUnsavedChanges()).toBe(true);

    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    const req = http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' });
    const body = req.request.body as SavePhaseBody;
    expect(body).toMatchObject({
      name: 'PPL + Upper', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, version: 'AAAAAAAAB9E=',
    });
    expect(body.sessions.map((s) => [s.id, s.name, s.weekday])).toEqual([['ss1', 'Push', null], ['ss2', 'Legs', 2], [null, 'Upper', 0]]);
    expect(body.sessions[1].exercises).toEqual([
      { id: 'x1', exerciseId: 'e2', sets: 3, reps: '6-8', rir: '1-2', restSeconds: 180, note: 'Chậm 3s' },
    ]);
    expect(body.sessions[2]).toEqual({
      id: null, name: 'Upper', type: null, muscleGroups: 'Đùi trước + Mông', durationMinutes: 75, note: 'Khởi động 5 phút đạp xe.', weekday: 0,
      exercises: [{ id: null, exerciseId: 'e3', sets: 3, reps: '12-15', rir: '0-1', restSeconds: 60, note: null }],
    });
    const saved = phase({ version: 'AAAAAAAAB9I=' });
    saved.sessions[0].weekday = null;
    saved.sessions.push({
      id: 'ss3', position: 2, name: 'Upper', type: null, muscleGroups: 'Đùi trước + Mông', durationMinutes: 75,
      note: 'Khởi động 5 phút đạp xe.', weekday: 0, exercises: [],
    } as PhaseDetail['sessions'][number]);
    req.flush(saved);
    await render();

    const done = el.querySelector('.done')!;
    expect(done.getAttribute('role')).toBe('status');
    expect(done.textContent?.trim()).toBe('Đã thêm buổi Upper vào thứ Hai. Quay lại soạn giáo án');
    expect(done.querySelector('a')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1');
    expect(week()[0]).toEqual(['T2', 'Upper', '']);
    expect(el.querySelectorAll('.preview li.new')).toHaveLength(0);
    expect(button('Thêm buổi vào lịch').disabled).toBe(true);
    expect(page.hasUnsavedChanges()).toBe(false);
  });

  // @BR-f05a-phase-buoi-tap-016: buổi mới chưa xếp ngày, chưa có bài vẫn lưu được
  it('adds an empty session without a day when the chosen day is clicked again', async () => {
    const { http, render, dayButton, fill, submit, text } = await setup();

    fill('#tb', 'Upper');
    dayButton('T3').click();
    await render();
    expect(dayButton('T3').getAttribute('aria-pressed')).toBe('false');
    expect(text('.day-note')).toBe('Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày.');
    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    const req = http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' });
    const body = req.request.body as SavePhaseBody;
    expect(body.sessions.map((s) => s.weekday)).toEqual([0, 2, null]);
    expect(body.sessions[2].exercises).toEqual([]);
    expect(body.sessions[2].durationMinutes).toBe(60);
    expect(body.sessions[2].muscleGroups).toBeNull();
    req.flush(phase());
    await render();
    expect(text('.done')).toBe('Đã thêm buổi Upper, chưa xếp ngày. Quay lại soạn giáo án');
  });

  // @BR-f05a-phase-buoi-tap-017
  it('requires a session name before calling the API', async () => {
    const { http, submit, text, el } = await setup();

    submit();

    http.expectNone({ method: 'GET', url: '/api/admin/phases/p1' });
    expect(text('.field-err')).toBe('Nhập tên buổi.');
    expect(el.querySelector('#tb')?.getAttribute('aria-invalid')).toBe('true');
  });

  it('removes a picked exercise', async () => {
    const { el, http, render, button, fill } = await setup();

    button('Chọn từ thư viện').click();
    await render();
    fill('select[aria-label="Bài tập từ thư viện"]', 'e4');
    button('Thêm vào buổi').click();
    http.expectOne('/api/admin/phase-exercise-defaults/e4').flush({
      exerciseId: 'e4', name: 'Hip Thrust', muscleGroup: 'Mông', equipment: 'Barbell', videoUrl: null,
      sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9', restSeconds: 120,
    });
    await render();
    (el.querySelector('button[aria-label="Bỏ Hip Thrust"]') as HTMLButtonElement).click();
    await render();

    expect(el.querySelector('.empty')).not.toBeNull();
  });

  it('shows the server message when the phase cannot be saved', async () => {
    const { el, http, render, fill, submit, text, button } = await setup();

    fill('#tb', 'Upper');
    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' })
      .flush({ code: 'phase.student_ended', title: 'Học viên đã kết thúc coaching.' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(text('.msg')).toBe('Học viên đã kết thúc coaching.');
    expect(el.querySelector('.done')).toBeNull();
    expect(button('Thêm buổi vào lịch').disabled).toBe(false);
  });

  // NFR-f05a-phase-buoi-tap-003
  it('asks before leaving with unsaved input', async () => {
    const { fill, page } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const guard = (c: SessionAddComponent) => unsavedChangesGuard(c, null!, null!, null!);

    expect(guard(page)).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
    fill('#tb', 'Upper');
    expect(guard(page)).toBe(false);
    expect(confirm).toHaveBeenCalledWith(UNSAVED_CHANGES_PROMPT);
  });

  it('is read-only for a student whose coaching has ended', async () => {
    const { el, button, text } = await setup('Ended');

    expect(text('.msg')).toBe('Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.');
    expect((el.querySelector('#tb') as HTMLInputElement).matches(':disabled')).toBe(true);
    expect(button('Thêm buổi vào lịch').matches(':disabled')).toBe(true);
  });

  it('resets the form after a successful add and keeps the success message', async () => {
    const { http, el, render, fill, submit, button, dayButton, page, text } = await setup();

    fill('#tb', 'Upper');
    fill('#gcb', 'Ghi chú');
    el.querySelector<HTMLButtonElement>('.chip')!.click();
    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    const saved = phase({ version: 'AAAAAAAAB9I=' });
    http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' }).flush(saved);
    await render();

    expect((el.querySelector('#tb') as HTMLInputElement).value).toBe('');
    expect(el.querySelectorAll('.chip.on')).toHaveLength(0);
    expect(text('.done')).toContain('Đã thêm buổi Upper');
    expect(page.hasUnsavedChanges()).toBe(false);
    expect(button('Thêm buổi vào lịch').disabled).toBe(true);
    expect(dayButton('T3').getAttribute('aria-pressed')).toBe('true');
    fill('#tb', 'Lower');
    expect(el.querySelector('.done')).toBeNull();
    expect(button('Thêm buổi vào lịch').disabled).toBe(false);
  });
});
