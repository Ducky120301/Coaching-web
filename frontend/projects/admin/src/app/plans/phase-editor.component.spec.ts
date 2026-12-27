import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Categories, ExerciseListItem } from '../exercises/exercise.models';
import { FoodListItem } from '../foods/food.models';
import { CoachingStatus } from '../students/student.models';
import { PhaseEditorComponent, VERSION_CONFLICT } from './phase-editor.component';
import { formatTarget, parseTarget } from './target-text';
import { DEFAULT_CHECKIN_METRICS, EMPTY_MENU, EMPTY_TARGETS, MealModel, MenuModel, PhaseDetail, SessionExercise } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const PHASE = '/api/admin/phases/p1';

const bench: SessionExercise = {
  id: 'se1', position: 1, exerciseId: 'x1', name: 'Barbell Bench Press', muscleGroup: 'Ngực', equipment: 'Barbell', videoUrl: null,
  sets: 3, reps: '6-8', rir: '1-2', rpe: '8-9', restSeconds: 150, note: null,
};
const arnold: SessionExercise = {
  id: 'se2', position: 2, exerciseId: 'x2', name: 'Arnold Press', muscleGroup: 'Vai', equipment: 'Dumbbell', videoUrl: null,
  sets: 3, reps: '8-10', rir: '2', rpe: '8', restSeconds: 90, note: 'Chậm',
};

function phase(overrides: Partial<PhaseDetail> = {}): PhaseDetail {
  return {
    id: 'p1', studentId: 's1', name: 'PPL + Upper', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
    goal: 'Recomp · giảm mỡ, tăng cơ', scheduleNote: null, status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=', originalMenu: null, supplements: [], targets: EMPTY_TARGETS, checkInMetrics: [...DEFAULT_CHECKIN_METRICS], menu: EMPTY_MENU,
    sessions: [
      { id: 'ss1', position: 1, name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null, weekday: 0,
        exercises: [bench, arnold] },
      { id: 'ss2', position: 2, name: 'Pull A', type: 'PULL', muscleGroups: 'Lưng + Vai sau + Tay trước', durationMinutes: null, note: null,
        weekday: 1, exercises: [] },
      { id: 'ss3', position: 3, name: 'Legs', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: null, exercises: [] },
    ],
    ...overrides,
  };
}

const LIBRARY: ExerciseListItem[] = [
  { id: 'x2', name: 'Arnold Press', muscleGroup: 'Vai', equipment: 'Dumbbell', hasVideo: false, isHidden: false },
  { id: 'x1', name: 'Barbell Bench Press', muscleGroup: 'Ngực', equipment: 'Barbell', hasVideo: false, isHidden: false },
  { id: 'x3', name: 'Pec Deck', muscleGroup: 'Ngực', equipment: 'Máy', hasVideo: true, isHidden: false },
];
const CATEGORIES: Categories = { muscleGroups: [{ id: 'g1', name: 'Ngực' }, { id: 'g2', name: 'Vai' }], equipment: [] };
const FOODS: FoodListItem[] = [
  { id: 'f-ca', name: 'Cá trắng', group: 'Protein', unit: 'Gram', kcal: 90, carb: 0, fat: 1, protein: 20, isHidden: false },
  { id: 'f-uc', name: 'Ức gà', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 23, isHidden: false },
];
const ZERO = { kcal: 0, carb: 0, fat: 0, protein: 0 };
const lunch = (quantity = 200): MealModel => ({
  id: 'm1', originalMealId: null, name: 'Bữa trưa', startTime: '12:00:00', endTime: '13:00:00',
  items: [{ id: 'i1', originalItemId: null, foodId: 'f-uc', name: 'Ức gà', group: 'Protein', unit: 'Gram', quantity,
    per: { kcal: 120, carb: 0, fat: 2.6, protein: 23 } }],
});
const menu = (meals: MealModel[]): MenuModel => ({ meals, totals: ZERO });

describe('PhaseEditorComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(initial: PhaseDetail = phase(), coachingStatus: CoachingStatus = 'Active') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseEditorComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(PHASE).flush(initial);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus });
    http.expectOne((r) => r.url === '/api/admin/exercises').flush(LIBRARY);
    http.expectOne('/api/admin/exercise-categories').flush(CATEGORIES);
    http.expectOne((r) => r.url === '/api/admin/foods').flush(FOODS);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const q = <T extends Element>(selector: string, root: ParentNode = el) => root.querySelector(selector) as T;
    const choose = (target: string | HTMLSelectElement, value: string) => {
      const c = typeof target === 'string' ? q<HTMLSelectElement>(target) : target;
      c.value = value;
      c.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    const type = (target: string | HTMLInputElement | HTMLTextAreaElement, value: string) => {
      const c = typeof target === 'string' ? q<HTMLInputElement>(target) : target;
      c.value = value;
      c.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const button = (text: string, root: ParentNode = el) =>
      [...root.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const tabs = (list: string) => [...el.querySelectorAll(`[role="tablist"][aria-label="${list}"] [role="tab"]`)] as HTMLButtonElement[];
    const tab = (list: string, label: string) => tabs(list).find((t) => t.textContent?.trim() === label)!;
    const field = (label: string) =>
      [...el.querySelectorAll('label.lbl')].find((l) => l.textContent?.trim().startsWith(label))!
        .querySelector('input, select') as HTMLInputElement & HTMLSelectElement;
    const day = (label: string) => q<HTMLSelectElement>(`select[aria-label="Buổi tập ${label}"]`);
    const rows = () => [...el.querySelectorAll('tbody tr')];
    const rowValues = (n: number) => [...rows()[n].querySelectorAll('select')].map((s) => s.value);
    const cell = (n: number, label: string) => q<HTMLSelectElement>(`select[aria-label="${label}"]`, rows()[n]);
    const component = fixture.componentInstance;
    return { fixture, http, el, render, q, choose, type, button, tabs, tab, field, day, rows, rowValues, cell, component };
  }

  // @BR-f05a-phase-buoi-tap-032: đổi tên bài trong thư viện không đổi giáo án — ô chọn hiện tên bản chụp lúc thêm
  it('shows the snapshot name of a session exercise even after the library renamed it', async () => {
    const renamed = phase({ sessions: [{ ...phase().sessions[0], exercises: [{ ...bench, name: 'Bench (tên lúc thêm)' }] }] });
    const { rows } = await setup(renamed);
    const select = rows()[0].querySelector<HTMLSelectElement>('select.cell.ex')!;
    expect(select.value).toBe('x1');
    expect(select.querySelector('option:checked')?.textContent?.trim()).toBe('Bench (tên lúc thêm)');
  });

  it('shows the header, the plan tabs and opens on the schedule tab', async () => {
    const { el, q, tabs, button, component } = await setup();

    expect(q('h1').textContent?.trim()).toBe('Soạn PPL + Upper');
    expect(q('.lead').textContent?.trim()).toBe('Giáo án của Phạm Hoàng Quân.');
    expect(q('.draft-badge').textContent?.trim()).toBe('Nháp');
    expect(button('Lưu nháp')).toBeDefined();
    expect([...el.querySelectorAll('.crumbs a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Phạm Hoàng Quân', '/hoc-vien/s1'],
      ['Giáo án', '/hoc-vien/s1/giao-an'],
    ]);
    expect(tabs('Phần giáo án').map((t) => [t.textContent?.trim(), t.getAttribute('aria-selected')])).toEqual([
      ['Tổng quan phase', 'false'],
      ['Lịch và buổi tập', 'true'],
      ['Dinh dưỡng', 'false'],
      ['Check-in và chỉ tiêu', 'false'],
    ]);
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  it('shows the overview fields of the phase', async () => {
    const { tab, q, fixture } = await setup();

    tab('Phần giáo án', 'Tổng quan phase').click();
    fixture.detectChanges();

    expect(q<HTMLInputElement>('#tp').value).toBe('PPL + Upper');
    expect(q<HTMLInputElement>('#bd').value).toBe('2026-11-30');
    expect(q<HTMLSelectElement>('#tl').value).toBe('4');
    expect(q<HTMLSelectElement>('#tl').selectedOptions[0].textContent?.trim()).toBe('4 tuần');
    expect(q<HTMLSelectElement>('#tl').options.length).toBe(52);
    expect(q<HTMLTextAreaElement>('#mtp').value).toBe('Recomp · giảm mỡ, tăng cơ');
  });

  // @BR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-007 @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-016
  it('shows the phase range, the weekly template and the sessions not placed yet', async () => {
    const { q, day, tabs } = await setup();

    expect(q('.range').textContent?.trim()).toBe('30/11 đến 27/12, 4 tuần, 4 buổi mỗi tuần');
    expect(['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'Chủ nhật'].map((d) => day(d).value)).toEqual(['0', '1', '', '', '', '', '']);
    expect(day('Thứ 2').selectedOptions[0].textContent?.trim()).toBe('PUSH');
    expect([...day('Thứ 4').options].map((o) => o.textContent?.trim())).toEqual(['OFF', 'PUSH', 'PULL', 'Buổi 3']);
    expect(q('.unplaced').textContent?.trim()).toBe('Chưa xếp ngày cho: Buổi 3 (Chưa chọn)');
    expect(tabs('Các buổi tập').map((t) => t.textContent?.trim())).toEqual(['Buổi 1: PUSH', 'Buổi 2: PULL', 'Buổi 3: Chưa chọn']);
    expect(q('#h-ed').textContent?.trim()).toBe('Buổi 1: PUSH');
  });

  // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 (@web "Chuyển buổi sang thứ khác")
  it('moves a session to another weekday and turns the old day off', async () => {
    const { el, day, choose, button, http, component } = await setup();

    choose(day('Thứ 4'), '0');

    expect(day('Thứ 2').value).toBe('');
    expect(day('Thứ 4').value).toBe('0');
    expect(el.querySelectorAll('.day.on').length).toBe(2);
    expect(component.hasUnsavedChanges()).toBe(true);

    choose(day('Thứ 4'), '1'); // buổi 2 rời Thứ 3, buổi 1 thành chưa xếp
    expect(day('Thứ 3').value).toBe('');
    expect(day('Thứ 4').value).toBe('1');

    button('Lưu nháp')!.click();
    const body = http.expectOne({ method: 'PUT', url: PHASE }).request.body;
    expect(body.sessions.map((s: { weekday: number | null }) => s.weekday)).toEqual([null, 2, null]);
  });

  // @BR-f05a-phase-buoi-tap-018
  it('prefills the muscle groups when a session type is chosen', async () => {
    const { tab, field, choose, tabs, q, fixture } = await setup();

    tab('Các buổi tập', 'Buổi 3: Chưa chọn').click();
    fixture.detectChanges();
    expect(field('Kiểu buổi').value).toBe('');
    expect(field('Tên buổi').value).toBe('Legs');

    choose(field('Kiểu buổi'), 'LEGS');

    expect(field('Nhóm cơ').value).toBe('Đùi trước + Đùi sau + Mông + Bắp chân');
    expect(tabs('Các buổi tập').map((t) => t.textContent?.trim())).toEqual(['Buổi 1: PUSH', 'Buổi 2: PULL', 'Buổi 3: LEGS']);
    expect(q('.unplaced').textContent?.trim()).toBe('Chưa xếp ngày cho: Buổi 3 (LEGS)');
    expect(q('#h-ed').textContent?.trim()).toBe('Buổi 3: LEGS');
  });

  // @BR-f05a-phase-buoi-tap-023 @BR-f05a-phase-buoi-tap-024 @BR-f05a-phase-buoi-tap-025 @BR-f05a-phase-buoi-tap-027
  it('lists the exercises with the plan dose values shown with en dashes', async () => {
    const { rows, rowValues, cell } = await setup();

    expect(rows().map((r) => r.querySelector('.letter')?.textContent?.trim())).toEqual(['A', 'B']);
    expect(rowValues(0)).toEqual(['x1', '3', '6-8', '1-2', '8-9', '150']);
    expect(rowValues(1)).toEqual(['x2', '3', '8-10', '2', '8', '90']);
    expect(cell(0, 'Reps').selectedOptions[0].textContent?.trim()).toBe('6–8');
    expect([...cell(0, 'Sets').options].map((o) => o.value)).toEqual(['1', '2', '3', '4', '5', '6']);
    expect([...cell(0, 'Reps').options].map((o) => o.textContent?.trim()))
      .toEqual(['5–6', '6–8', '8–10', '8–12', '8–20', '10–12', '10–15', '12–15', '15–20', '20–30', 'AMRAP']);
    expect([...cell(0, 'RIR').options].map((o) => o.textContent?.trim())).toEqual(['0', '1', '2', '3', '4', '0–1', '1–2', '2–3']);
    expect([...cell(0, 'RPE').options].map((o) => o.textContent?.trim())).toEqual(['6', '7', '8', '9', '10', '7–8', '8–9', '9–10']);
    expect([...cell(0, 'Nghỉ').options].map((o) => o.textContent?.trim())).toEqual(['45s', '60s', '90s', '120s', '150s', '180s', '240s']);
    expect((rows()[1].querySelector('input') as HTMLInputElement).value).toBe('Chậm');
  });

  // @BR-f05a-phase-buoi-tap-020: chỉ bài không ẩn, nhóm theo nhóm cơ; bài đã ẩn sau khi thêm vẫn hiện tên bản chụp
  it('offers the visible library grouped by muscle group and keeps a snapshot that left the library', async () => {
    const { cell } = await setup(phase({
      sessions: [{
        id: 'ss1', position: 1, name: 'Push A', type: 'PUSH', muscleGroups: null, durationMinutes: null, note: null, weekday: 0,
        exercises: [{ ...bench, exerciseId: 'x9', name: 'Old Fly' }],
      }],
    }));

    const select = cell(0, 'Bài tập A');
    expect([...select.querySelectorAll('optgroup')].map((g) => [g.label, [...g.querySelectorAll('option')].map((o) => o.textContent?.trim())]))
      .toEqual([
        ['Ngực', ['Barbell Bench Press', 'Pec Deck']],
        ['Vai', ['Arnold Press']],
        ['Khác', ['Old Fly']],
      ]);
    expect(select.value).toBe('x9');
    expect(select.options[0].textContent?.trim()).toBe('Chọn bài tập');
  });

  // @BR-f05a-phase-buoi-tap-026 (@web "Nhập một chỉ số, chỉ số còn lại tự tính")
  it.each([
    ['RIR', '2', 'RPE', '8'],
    ['RIR', '0-1', 'RPE', '9-10'],
    ['RPE', '7', 'RIR', '3'],
    ['RPE', '7-8', 'RIR', '2-3'],
  ])('choosing %s %s sets %s to %s', async (from, value, other, expected) => {
    const { cell, choose } = await setup();

    choose(cell(0, from), value);

    expect(cell(0, other).value).toBe(expected);
  });

  // @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-034
  it('adds a row with the default dose, fills the library default dose once an exercise is chosen, and blocks saving a blank row', async () => {
    const { button, rows, rowValues, cell, choose, http, render, q } = await setup();

    button('+ Thêm bài')!.click();
    await render();
    expect(rows().length).toBe(3);
    expect(rowValues(2)).toEqual(['', '3', '8-10', '1-2', '8-9', '120']);

    button('Lưu nháp')!.click();
    await render();
    expect(q('[role="alert"]').textContent?.trim()).toBe('Chọn bài tập cho mọi dòng của Buổi 1 trước khi lưu.');
    http.expectNone({ method: 'PUT' });

    choose(cell(2, 'Bài tập C'), 'x1'); // cùng bài với dòng A — được lặp
    http.expectOne('/api/admin/phase-exercise-defaults/x1').flush({
      exerciseId: 'x1', name: 'Barbell Bench Press', muscleGroup: 'Ngực', equipment: 'Barbell', videoUrl: null,
      sets: 4, reps: '10-12', rir: '2', rpe: '8', restSeconds: 90,
    });
    await render();

    expect(rowValues(2)).toEqual(['x1', '4', '10-12', '2', '8', '90']);
  });

  // @BR-f05a-phase-buoi-tap-022
  it('reorders and removes exercises', async () => {
    const { rows, rowValues, button, fixture, q } = await setup();

    expect(button('↑', rows()[0])!.disabled).toBe(true);
    expect(button('↓', rows()[1])!.disabled).toBe(true);

    button('↓', rows()[0])!.click();
    fixture.detectChanges();
    expect([rowValues(0)[0], rowValues(1)[0]]).toEqual(['x2', 'x1']);

    button('✕', rows()[0])!.click();
    fixture.detectChanges();
    button('✕', rows()[0])!.click();
    fixture.detectChanges();
    expect(rows().length).toBe(0);
    expect(q('.empty').textContent?.trim()).toBe('Buổi này chưa có bài. Bấm Thêm bài để bắt đầu.');
  });

  // @BR-f05a-phase-buoi-tap-019
  it('removes a session after confirmation and frees its weekday', async () => {
    const { button, tabs, day, fixture } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    button('Xoá buổi')!.click();
    fixture.detectChanges();

    expect(confirm).toHaveBeenCalledWith('Xoá Buổi 1: PUSH? Các bài trong buổi cũng bị xoá.');
    expect(tabs('Các buổi tập').map((t) => t.textContent?.trim())).toEqual(['Buổi 1: PULL', 'Buổi 2: Chưa chọn']);
    expect(day('Thứ 2').value).toBe('');
    expect(day('Thứ 3').value).toBe('0');
  });

  // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-010 @ADR-f05a-phase-buoi-tap-003: lưu trọn phase, chỉ gửi RIR
  it('saves the whole phase as a draft and shows the save time', async () => {
    const { tab, type, fixture, button, http, render, q, rows, component } = await setup();

    tab('Phần giáo án', 'Tổng quan phase').click();
    fixture.detectChanges();
    type('#tp', 'PPL + Upper v2');
    type('#mtp', '   ');
    tab('Phần giáo án', 'Lịch và buổi tập').click();
    fixture.detectChanges();
    type(rows()[0].querySelector('input') as HTMLInputElement, 'Siết bụng');

    button('Lưu nháp')!.click();
    fixture.detectChanges();
    const req = http.expectOne({ method: 'PUT', url: PHASE });
    expect(req.request.body).toEqual({
      name: 'PPL + Upper v2', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, version: 'AAAAAAAAB9E=',
      sessions: [
        {
          id: 'ss1', name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null, weekday: 0,
          exercises: [
            { id: 'se1', exerciseId: 'x1', sets: 3, reps: '6-8', rir: '1-2', restSeconds: 150, note: 'Siết bụng' },
            { id: 'se2', exerciseId: 'x2', sets: 3, reps: '8-10', rir: '2', restSeconds: 90, note: 'Chậm' },
          ],
        },
        { id: 'ss2', name: 'Pull A', type: 'PULL', muscleGroups: 'Lưng + Vai sau + Tay trước', durationMinutes: null, note: null, weekday: 1, exercises: [] },
        { id: 'ss3', name: 'Legs', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: null, exercises: [] },
      ],
      // F05b (Task 8): tab Dinh dưỡng luôn gửi trọn thực đơn + thực phẩm bổ sung
      meals: [], pinOriginalMenu: false, supplements: [],
      // F05b (Task 9): tab Check-in và chỉ tiêu luôn gửi chỉ tiêu + chỉ số check-in
      targets: EMPTY_TARGETS, checkInMetrics: ['Weight', 'Steps', 'Sleep', 'Adherence'],
    });
    expect(button('Lưu nháp')!.disabled).toBe(true);

    req.flush(phase({ name: 'PPL + Upper v2', goal: null, version: 'AAAAAAAAB9I=' }));
    await render();

    expect(q('h1').textContent?.trim()).toBe('Soạn PPL + Upper v2');
    expect(q('.lead').textContent?.trim()).toMatch(/^Đã lưu nháp lúc \d{2}:\d{2}\.$/);
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  // @BR-f05a-phase-buoi-tap-029
  it('reports a version conflict and reloads the latest phase', async () => {
    const { button, type, rows, http, render, q, component } = await setup();
    type(rows()[0].querySelector('input') as HTMLInputElement, 'Siết bụng');

    button('Lưu nháp')!.click();
    http.expectOne({ method: 'PUT', url: PHASE }).flush(
      { code: 'phase.version_conflict', title: VERSION_CONFLICT },
      { status: 409, statusText: 'Conflict' },
    );
    await render();
    expect(q('[role="alert"]').textContent).toContain(VERSION_CONFLICT);
    expect(component.hasUnsavedChanges()).toBe(true);

    button('Tải lại')!.click();
    http.expectOne({ method: 'GET', url: PHASE }).flush(phase({ name: 'Bản mới', version: 'AAAAAAAAB9M=' }));
    await render();

    expect(q('h1').textContent?.trim()).toBe('Soạn Bản mới');
    expect(q('[role="alert"]')).toBeNull();
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  // @BR-f05a-phase-buoi-tap-008: câu báo của server, không có "Tải lại"
  it('shows other save errors from the server', async () => {
    const { button, http, render, q } = await setup();

    button('Lưu nháp')!.click();
    http.expectOne({ method: 'PUT', url: PHASE }).flush(
      { code: 'phase.overlaps', title: 'Trùng ngày với phase Phase 1 (30/11–27/12).' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();

    expect(q('[role="alert"]').textContent?.trim()).toBe('Trùng ngày với phase Phase 1 (30/11–27/12).');
    expect(button('Tải lại')).toBeUndefined();
  });

  // NFR-f05a-phase-buoi-tap-003
  it('asks the browser to confirm leaving only when there are unsaved changes', async () => {
    const { choose, cell } = await setup();
    const leave = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };

    expect(leave()).toBe(false);
    choose(cell(0, 'Sets'), '5');
    expect(leave()).toBe(true);
  });

  // @BR-f05a-phase-buoi-tap-031
  it('is read-only for a student whose coaching has ended', async () => {
    const { q, button, field, cell, tab } = await setup(phase(), 'Ended');

    expect(q('.msg').textContent?.trim()).toBe('Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.');
    expect(button('Lưu nháp')!.disabled).toBe(true);
    expect(button('Xoá buổi')).toBeUndefined();
    expect(field('Tên buổi').matches(':disabled')).toBe(true);
    expect(cell(0, 'Sets').matches(':disabled')).toBe(true);
    expect(button('+ Thêm bài')!.matches(':disabled')).toBe(true);
    expect(tab('Các buổi tập', 'Buổi 2: PULL').matches(':disabled')).toBe(false);
  });

  it('locks every input while saving so edits are not lost', async () => {
    const { button, http, render, field, cell, day } = await setup();

    button('Lưu nháp')!.click();
    await render();
    expect(field('Tên buổi').matches(':disabled')).toBe(true);
    expect(cell(0, 'Sets').matches(':disabled')).toBe(true);
    expect(day('Thứ 2').matches(':disabled')).toBe(true);
    expect(button('+ Thêm bài')!.matches(':disabled')).toBe(true);

    http.expectOne({ method: 'PUT', url: PHASE }).flush(phase());
    await render();
    expect(field('Tên buổi').matches(':disabled')).toBe(false);
  });

  it('disables saving while the library defaults of a chosen exercise are pending', async () => {
    const { button, cell, choose, http, render } = await setup();

    button('+ Thêm bài')!.click();
    await render();
    choose(cell(2, 'Bài tập C'), 'x3');
    await render();
    expect(button('Lưu nháp')!.disabled).toBe(true);

    http.expectOne('/api/admin/phase-exercise-defaults/x3').flush({
      exerciseId: 'x3', name: 'Pec Deck', muscleGroup: 'Ngực', equipment: 'Máy', videoUrl: null, sets: 3, reps: '10-12', rir: '2', rpe: '8', restSeconds: 90,
    });
    await render();
    expect(button('Lưu nháp')!.disabled).toBe(false);
  });

  it('shows the empty schedule when the phase has no session yet', async () => {
    const { q, el } = await setup(phase({ sessions: [] }));

    expect(q('.empty').textContent?.trim()).toBe('Phase chưa có buổi tập.');
    expect(el.querySelector('[role="tablist"][aria-label="Các buổi tập"]')).toBeNull();
    expect(q('.unplaced')).toBeNull();
  });

  it('links to the add-session screen from the empty schedule', async () => {
    const { q } = await setup(phase({ sessions: [] }));

    const link = q<HTMLAnchorElement>('a.add-session');
    expect(link.textContent?.trim()).toBe('+ Thêm buổi');
    expect(link.getAttribute('href')).toMatch(/\/giao-an\/p1\/them-buoi$/);
  });

  it('links to the add-session screen from the session card and hides it when read-only', async () => {
    const first = await setup();
    const link = first.q<HTMLAnchorElement>('a.add-session');
    expect(link.textContent?.trim()).toBe('+ Thêm buổi');
    expect(link.getAttribute('href')).toMatch(/\/giao-an\/p1\/them-buoi$/);
    first.fixture.destroy();
    TestBed.resetTestingModule();

    const ended = await setup(phase(), 'Ended');
    expect(ended.q('a.add-session')).toBeNull();
  });

  describe('tab Dinh dưỡng', () => {
    const openNutrition = async (s: Awaited<ReturnType<typeof setup>>) => {
      s.tab('Phần giáo án', 'Dinh dưỡng').click();
      await s.render();
    };

    it('shows the menu and the supplements of the phase', async () => {
      const s = await setup(phase({ menu: menu([lunch()]), supplements: [{ name: 'Creatine', dose: '5 gram', group: 'PreWorkout', timing: null, schedule: 'TrainingDays' }] }));
      await openNutrition(s);

      expect(s.tab('Phần giáo án', 'Dinh dưỡng').getAttribute('aria-selected')).toBe('true');
      expect(s.q('app-menu-editor')).not.toBeNull();
      expect(s.q('app-supplements-editor')).not.toBeNull();
      expect(s.q<HTMLInputElement>('input[aria-label="Giờ bắt đầu Bữa trưa"]').value).toBe('12:00'); // "12:00:00" của API → "HH:mm"
      expect(s.q<HTMLInputElement>('input[aria-label="Tên Pre-workout 1"]').value).toBe('Creatine');
      expect(s.component.hasUnsavedChanges()).toBe(false);
    });

    // NFR-f05b-thuc-don-chi-tieu-004 + @BR-f05b-thuc-don-chi-tieu-001: menu/supplement edits make the phase dirty; PUT sends them
    it('marks the phase dirty and sends meals and supplements with "Lưu nháp"', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }));
      await openNutrition(s);

      const quantity = s.q<HTMLInputElement>('[data-testid="item-quantity"]');
      s.type(quantity, '250');
      s.q<HTMLButtonElement>('button[aria-label="Thêm thực phẩm bổ sung Vitamin"]').click();
      await s.render();
      s.type('input[aria-label="Tên Vitamin 1"]', ' Vitamin C ');
      expect(s.component.hasUnsavedChanges()).toBe(true);

      s.button('Lưu nháp')!.click();
      const req = s.http.expectOne({ method: 'PUT', url: PHASE });
      expect(req.request.body).toMatchObject({
        meals: [{ id: 'm1', originalMealId: null, name: 'Bữa trưa', startTime: '12:00', endTime: '13:00',
          items: [{ id: 'i1', originalItemId: null, foodId: 'f-uc', quantity: 250 }] }],
        pinOriginalMenu: false,
        supplements: [{ name: 'Vitamin C', dose: null, group: 'Vitamin', timing: null }],
      });
      req.flush(phase({ menu: menu([lunch(250)]), supplements: [{ name: 'Vitamin C', dose: null, group: 'Vitamin', timing: null, schedule: 'EveryDay' }], version: 'v2' }));
      await s.render();
      expect(s.component.hasUnsavedChanges()).toBe(false);
    });

    // @ADR-f05b-thuc-don-chi-tieu-006 @BR-f05b-thuc-don-chi-tieu-023
    it('pins the current menu locally: no marks, restore disabled, PUT sends pinOriginalMenu and the server lineage', async () => {
      const original = menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]);
      const changed = { ...lunch(250), originalMealId: 'om1', items: [{ ...lunch(250).items[0], originalItemId: 'oi1' }] };
      const s = await setup(phase({ menu: menu([changed]), originalMenu: original }));
      await openNutrition(s);
      expect(s.q('[data-testid="item-row"]').classList.contains('differs')).toBe(true);

      s.button('Chốt làm thực đơn gốc')!.click();
      await s.render();

      expect(s.q('[data-testid="item-row"]').classList.contains('differs')).toBe(false);
      expect(s.button('Về thực đơn gốc')!.disabled).toBe(true);
      expect(s.component.hasUnsavedChanges()).toBe(true);
      s.button('Lưu nháp')!.click();
      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        pinOriginalMenu: true,
        meals: [{ id: 'm1', originalMealId: 'om1', items: [{ id: 'i1', originalItemId: 'oi1', foodId: 'f-uc', quantity: 250 }] }],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-003 (b): "Về thực đơn gốc" rồi "Chốt" trước khi lưu vẫn gửi lineage
    // server → server chép bản chụp lúc chốt, không chụp lại thư viện (thực phẩm đã sửa/ẩn sau khi chốt)
    it('keeps the server lineage when pinning after restoring the original menu', async () => {
      const original = menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]);
      const changed = { ...lunch(), originalMealId: 'om1', items: [{ ...lunch().items[0], foodId: 'f-ca', name: 'Cá trắng', quantity: 230, originalItemId: 'oi1' }] };
      const s = await setup(phase({ menu: menu([changed]), originalMenu: original }));
      await openNutrition(s);

      s.button('Về thực đơn gốc')!.click();
      await s.render();
      s.button('Chốt làm thực đơn gốc')!.click();
      await s.render();
      s.type(s.q<HTMLInputElement>('[data-testid="item-quantity"]'), '210');
      await s.render();
      s.button('Lưu nháp')!.click();

      const body = s.http.expectOne({ method: 'PUT', url: PHASE }).request.body;
      expect(body).toMatchObject({
        pinOriginalMenu: true,
        // BUG-02: lần chốt mang thực đơn lúc bấm Chốt (200), lượng sửa sau đó (210) được lưu ở lệnh kế tiếp
        meals: [{ id: null, originalMealId: 'om1', items: [{ id: null, originalItemId: 'oi1', foodId: 'f-uc', quantity: 200 }] }],
      });
    });

    // BUG-02 @BR-f05b-thuc-don-chi-tieu-023: bản gốc = thực đơn lúc bấm Chốt; sửa sau khi chốt (trước "Lưu nháp") là khác gốc
    it('keeps the menu at pin time as the original when the menu is edited before saving', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }));
      await openNutrition(s);

      s.button('Chốt làm thực đơn gốc')!.click();
      await s.render();
      s.type(s.q<HTMLInputElement>('[data-testid="item-quantity"]'), '300');
      await s.render();

      expect(s.q('[data-testid="item-row"]').classList.contains('differs')).toBe(true);
      expect(s.button('Về thực đơn gốc')!.disabled).toBe(false);
      s.button('Lưu nháp')!.click();
      // (1) chốt đúng thực đơn lúc bấm Chốt
      const pin = s.http.expectOne({ method: 'PUT', url: PHASE });
      expect(pin.request.body).toMatchObject({
        version: 'AAAAAAAAB9E=', pinOriginalMenu: true,
        meals: [{ id: 'm1', originalMealId: null, items: [{ id: 'i1', originalItemId: null, foodId: 'f-uc', quantity: 200 }] }],
      });
      const pinnedLunch = { ...lunch(), originalMealId: 'om1', items: [{ ...lunch().items[0], originalItemId: 'oi1' }] };
      pin.flush(phase({ menu: menu([pinnedLunch]), originalMenu: menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]), version: 'v2' }));
      await s.render();
      // (2) rồi lưu thực đơn đang soạn, nối vào bản gốc server vừa chốt
      const save = s.http.expectOne({ method: 'PUT', url: PHASE });
      expect(save.request.body).toMatchObject({
        version: 'v2', pinOriginalMenu: false,
        meals: [{ id: 'm1', originalMealId: 'om1', items: [{ id: 'i1', originalItemId: 'oi1', foodId: 'f-uc', quantity: 300 }] }],
      });
      const savedLunch = { ...lunch(300), originalMealId: 'om1', items: [{ ...lunch(300).items[0], originalItemId: 'oi1' }] };
      save.flush(phase({ menu: menu([savedLunch]), originalMenu: menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]), version: 'v3' }));
      await s.render();
      expect(s.component.hasUnsavedChanges()).toBe(false);
      expect(s.q('[data-testid="item-row"]').classList.contains('differs')).toBe(true);
    });

    // @BR-f05b-thuc-don-chi-tieu-027: về gốc gửi lineage của bản gốc server (món không id, có originalItemId)
    it('restores the server original menu and sends it with its lineage', async () => {
      const original = menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]);
      const changed = { ...lunch(), originalMealId: 'om1', items: [{ ...lunch().items[0], foodId: 'f-ca', name: 'Cá trắng', quantity: 230, originalItemId: 'oi1' }] };
      const s = await setup(phase({ menu: menu([changed]), originalMenu: original }));
      await openNutrition(s);

      s.button('Về thực đơn gốc')!.click();
      await s.render();
      s.button('Lưu nháp')!.click();

      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        pinOriginalMenu: false,
        meals: [{ originalMealId: 'om1', items: [{ originalItemId: 'oi1', foodId: 'f-uc', quantity: 200 }] }],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-022: món đổi chưa có lượng thì chưa lưu
    it('does not save while an item has no quantity and opens the nutrition tab', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }));
      await openNutrition(s);
      s.type(s.q<HTMLInputElement>('[data-testid="item-quantity"]'), '');
      s.tab('Phần giáo án', 'Lịch và buổi tập').click();
      await s.render();

      s.button('Lưu nháp')!.click();
      await s.render();

      s.http.expectNone({ method: 'PUT', url: PHASE });
      expect(s.tab('Phần giáo án', 'Dinh dưỡng').getAttribute('aria-selected')).toBe('true');
      expect(s.q('[role="alert"]').textContent?.trim()).toBe('Nhập lượng cho mọi món trong thực đơn trước khi lưu.');
    });

    // BUG-02 @BR-f05b-thuc-don-chi-tieu-022 @BR-f05b-thuc-don-chi-tieu-023: chốt lúc còn món chưa có lượng → lệnh chốt (gửi thực đơn
    // lúc bấm Chốt) bị server từ chối mãi tới khi chốt lại → không cho chốt, báo nhập lượng trước
    it('refuses to pin while an item has no quantity', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }));
      await openNutrition(s);
      s.type(s.q<HTMLInputElement>('[data-testid="item-quantity"]'), '');
      await s.render();

      s.button('Chốt làm thực đơn gốc')!.click();
      await s.render();

      expect(s.q('[role="alert"]').textContent?.trim()).toBe('Nhập lượng cho mọi món trước khi chốt thực đơn gốc.');
      s.type(s.q<HTMLInputElement>('[data-testid="item-quantity"]'), '250');
      await s.render();
      s.button('Lưu nháp')!.click();
      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        pinOriginalMenu: false,
        meals: [{ items: [{ foodId: 'f-uc', quantity: 250 }] }],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-048: học viên đã kết thúc → tab chỉ xem
    it('disables the nutrition editors when the student has ended coaching', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }), 'Ended');
      await openNutrition(s);

      expect([...s.el.querySelectorAll<HTMLFieldSetElement>('app-menu-editor fieldset, app-supplements-editor fieldset')].map((f) => f.disabled))
        .toEqual([true, true]);
    });
  });

  describe('tab Check-in và chỉ tiêu', () => {
    type Setup = Awaited<ReturnType<typeof setup>>;
    const openCheckIn = async (s: Setup) => {
      s.tab('Phần giáo án', 'Check-in và chỉ tiêu').click();
      await s.render();
    };
    const field = (s: Setup, label: string) => {
      const l = [...s.el.querySelectorAll<HTMLLabelElement>('app-targets-editor .field > label')].find((x) => x.textContent?.trim() === label)!;
      return s.q<HTMLInputElement>(`#${l.htmlFor}`);
    };
    const change = async (s: Setup, label: string, value: string) => {
      const input = field(s, label);
      input.value = value;
      input.dispatchEvent(new Event('change'));
      await s.render();
    };
    const metric = (s: Setup, label: string) =>
      [...s.el.querySelectorAll('app-targets-editor fieldset.checkin label')].find((x) => x.textContent?.trim() === label)!
        .querySelector('input') as HTMLInputElement;
    const steps = { kind: 'Range' as const, from: 10000, to: 12000 };

    // @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-043 + NFR-f05b-thuc-don-chi-tieu-004
    it('shows the targets and check-in metrics, marks dirty and sends them with "Lưu nháp"', async () => {
      const s = await setup(phase({
        targets: { steps, sleep: null, water: null, salt: null, weight: null },
        checkInMetrics: [{ code: 'Weight', frequency: 'Daily' }, { code: 'Waist', frequency: 'Weekly' }],
      }));
      await openCheckIn(s);

      expect(field(s, 'Chỉ tiêu bước mỗi ngày').value).toBe(formatTarget('steps', steps));
      expect([metric(s, 'Cân nặng').checked, metric(s, 'Bước').checked, metric(s, 'Vòng eo (mỗi tuần)').checked]).toEqual([true, false, true]);
      expect(s.component.hasUnsavedChanges()).toBe(false);

      await change(s, 'Nước', '3 lít');
      metric(s, 'Vòng eo (mỗi tuần)').click();
      await s.render();
      expect(s.component.hasUnsavedChanges()).toBe(true);

      s.button('Lưu nháp')!.click();
      const water = parseTarget('water', '3 lít');
      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        targets: { steps, sleep: null, water: water.ok ? water.value : 'không đọc được', salt: null, weight: null },
        checkInMetrics: ['Weight'],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-036: chữ không đọc được thì chưa lưu
    it('does not save while a target cannot be read and opens the tab', async () => {
      const s = await setup();
      await openCheckIn(s);
      await change(s, 'Muối', 'khoảng 5 gram');
      s.tab('Phần giáo án', 'Lịch và buổi tập').click();
      await s.render();

      s.button('Lưu nháp')!.click();
      await s.render();

      s.http.expectNone({ method: 'PUT', url: PHASE });
      expect(s.tab('Phần giáo án', 'Check-in và chỉ tiêu').getAttribute('aria-selected')).toBe('true');
      expect(s.q('[role="alert"]').textContent?.trim()).toBe('Sửa chỉ tiêu chưa hợp lệ trước khi lưu.');
    });

    // @BR-f05b-thuc-don-chi-tieu-037: lỗi target.* của server đặt cạnh ô theo extensions.field
    it('puts a target.* server error next to its field', async () => {
      const s = await setup();
      await openCheckIn(s);

      s.button('Lưu nháp')!.click(); // web đã kiểm (Task 6 parseTarget) nhưng server vẫn kiểm lại — giả lập server trả lỗi cho ô Nước
      s.http.expectOne({ method: 'PUT', url: PHASE }).flush(
        { title: 'Chỉ tiêu nước không được âm.', status: 400, code: 'target.negative', field: 'water' },
        { status: 400, statusText: 'Bad Request' });
      await s.render();

      expect(field(s, 'Nước').parentElement!.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Chỉ tiêu nước không được âm.');
      expect(s.tab('Phần giáo án', 'Check-in và chỉ tiêu').getAttribute('aria-selected')).toBe('true');
    });

    // NFR-f05b-thuc-don-chi-tieu-003: phase có trước F05b (chỉ tiêu trống, 4 chỉ số mặc định) mở được
    it('opens a phase without targets with the four default metrics ticked', async () => {
      const s = await setup(phase({
        targets: { steps: null, sleep: null, water: null, salt: null, weight: null },
        checkInMetrics: ['Weight', 'Steps', 'Sleep', 'Adherence'].map((code) => ({ code: code as 'Weight', frequency: 'Daily' as const })),
      }));
      await openCheckIn(s);

      expect(['Chỉ tiêu bước mỗi ngày', 'Giấc ngủ', 'Cân nặng', 'Nước', 'Muối'].map((l) => field(s, l).value)).toEqual(['', '', '', '', '']);
      expect(metric(s, 'Vòng eo (mỗi tuần)').checked).toBe(false);
      expect(metric(s, 'Tuân thủ tập và ăn').checked).toBe(true);
    });

    it('disables the tab when the student has ended coaching', async () => {
      const s = await setup(phase(), 'Ended');
      await openCheckIn(s);

      expect(s.q<HTMLFieldSetElement>('app-targets-editor fieldset.edit-area').disabled).toBe(true);
    });
  });

  // @ADR-f06a-phat-hanh-vong-doi-013: phase Nháp → nút "Xem trước và phát hành" mở route phat-hanh (guard hỏi nếu còn thay đổi)
  describe('xem trước và phát hành', () => {
    const publishLink = (el: HTMLElement) =>
      [...el.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Xem trước và phát hành') as HTMLAnchorElement | undefined;

    it('links a draft phase to the publish screen', async () => {
      const { el } = await setup();

      expect(publishLink(el)?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1/phat-hanh');
      expect(publishLink(el)?.classList.contains('primary')).toBe(true);
    });

    it('hides the link once the phase is published or the student has ended coaching', async () => {
      const scheduled = await setup(phase({ status: 'Scheduled' }));
      expect(publishLink(scheduled.el)).toBeUndefined();
      TestBed.resetTestingModule();

      const ended = await setup(phase(), 'Ended');
      expect(publishLink(ended.el)).toBeUndefined();
    });
  });
  // @ADR-f06a-phat-hanh-vong-doi-013: màn Soạn theo trạng thái phase (*suy ra*)
  describe('theo trạng thái phase', () => {
    const notice = (el: HTMLElement) => el.querySelector('p.msg[role="status"]')?.textContent?.trim();

    // @BR-f06a-phat-hanh-vong-doi-030: phase Đã lên lịch sửa được như nháp, nút đổi chữ "Lưu thay đổi"
    it('lets a scheduled phase be edited and saved as a change', async () => {
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      expect(notice(s.el)).toBe('Phase đã lên lịch, bắt đầu 08/12/2026. Thay đổi được lưu ngay, phase vẫn đã lên lịch.');
      expect(s.button('Lưu nháp')).toBeUndefined();
      expect(s.button('Lưu thay đổi')?.disabled).toBe(false);
      expect(s.button('Thu hồi về nháp')?.disabled).toBe(false);
      expect(s.field('Tên buổi').matches(':disabled')).toBe(false);
    });

    // @BR-f06a-phat-hanh-vong-doi-031: lưu bị từ chối → câu báo + mọi buổi vi phạm
    it('lists every session issue when saving a scheduled phase is rejected', async () => {
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      s.button('Lưu thay đổi')!.click();
      s.http.expectOne({ method: 'PUT', url: PHASE }).flush(
        { code: 'phase.not_publishable', title: 'Phase chưa đủ điều kiện phát hành.', issues: [
          { code: 'session_without_exercises', text: 'Buổi Pull A chưa có bài.', sessions: ['Pull A'] },
          { code: 'session_unscheduled', text: 'Buổi Legs chưa xếp vào thứ nào.', sessions: ['Legs'] },
        ] },
        { status: 400, statusText: 'Bad Request' },
      );
      await s.render();

      expect(s.el.querySelector('div[role="alert"] > p.msg')?.textContent?.trim()).toBe('Phase chưa đủ điều kiện phát hành.');
      expect(s.el.querySelector('div[role="alert"] > ul.issues')).not.toBeNull(); // trong khối alert để trình đọc màn hình đọc cả danh sách buổi
      expect([...s.el.querySelectorAll('ul.issues li')].map((li) => li.textContent?.trim()))
        .toEqual(['Buổi Pull A chưa có bài.', 'Buổi Legs chưa xếp vào thứ nào.']);
    });

    // @BR-f06a-phat-hanh-vong-doi-028: thu hồi sau khi xác nhận → màn về Nháp
    it('unschedules after confirmation and shows the draft again', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      s.button('Thu hồi về nháp')!.click();
      expect(confirm).toHaveBeenCalledWith('Thu hồi PPL + Upper về nháp? Học viên sẽ không nhận phase này cho tới khi phát hành lại.');
      const req = s.http.expectOne({ method: 'POST', url: `${PHASE}/unschedule` });
      expect(req.request.body).toEqual({ version: 'AAAAAAAAB9E=' });
      req.flush(phase({ status: 'Draft', startDate: '2026-12-08', version: 'AAAAAAAAB+A=' }));
      await s.render();

      expect(s.el.querySelector('.draft-badge')?.textContent?.trim()).toBe('Nháp');
      expect(notice(s.el)).toBeUndefined();
      expect(s.button('Lưu nháp')).toBeDefined();
      expect(s.button('Thu hồi về nháp')).toBeUndefined();
    });

    // Final review: thu hồi sẽ bỏ thay đổi chưa lưu → tắt nút khi còn thay đổi; lưu xong ghi "Đã lưu" (không "nháp") vì phase vẫn đã lên lịch
    it('disables the unschedule button while there are unsaved changes and words the saved line for a scheduled phase', async () => {
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));
      expect(s.button('Thu hồi về nháp')?.disabled).toBe(false);

      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();
      s.type('#tp', 'PPL + Upper v2');

      expect(s.component.hasUnsavedChanges()).toBe(true);
      expect(s.button('Thu hồi về nháp')?.disabled).toBe(true);

      s.button('Lưu thay đổi')!.click();
      s.http.expectOne({ method: 'PUT', url: PHASE }).flush(phase({ status: 'Scheduled', startDate: '2026-12-08', name: 'PPL + Upper v2' }));
      await s.render();

      expect(s.q('.lead').textContent?.trim()).toMatch(/^Đã lưu lúc \d{2}:\d{2}\.$/);
      expect(s.button('Thu hồi về nháp')?.disabled).toBe(false);
    });

    it('keeps the phase scheduled when the coach cancels the confirmation', async () => {
      vi.spyOn(window, 'confirm').mockReturnValue(false);
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      s.button('Thu hồi về nháp')!.click();

      s.http.expectNone(`${PHASE}/unschedule`);
      expect(s.button('Thu hồi về nháp')).toBeDefined();
    });

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: Đang chạy / Kết thúc chỉ xem — mọi vùng sửa tắt, không nút lưu
    it.each([
      ['Running', null, 'Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.'],
      ['Ended', '2026-12-01', 'Phase đã kết thúc ngày 01/12/2026. Chỉ xem được.'],
      // @BR-f10-chuyen-phase-015: Tạm dừng chỉ xem, không có phiên bản
      ['Paused', null, 'Phase đang tạm dừng từ 01/12/2026. Chỉ xem được.'],
    ] as const)('is read-only for a %s phase', async (status, endedOn, text) => {
      const s = await setup(phase({ status, endedOn, pausedSince: status === 'Paused' ? '2026-12-01' : null }));

      expect(notice(s.el)).toBe(text);
      expect(s.button('Lưu nháp')).toBeUndefined();
      expect(s.button('Lưu thay đổi')).toBeUndefined();
      expect(s.button('Thu hồi về nháp')).toBeUndefined();
      expect(s.field('Tên buổi').matches(':disabled')).toBe(true);
      expect(s.button('Xoá buổi')).toBeUndefined();
      expect(s.q('a.add-session')).toBeNull();
    });
  });

  describe('phiên bản giáo án (F06b)', () => {
    beforeEach(() => {
      vi.useFakeTimers({ toFake: ['Date'] });
      vi.setSystemTime(new Date('2026-11-23T03:00:00Z')); // 10:00 ngày 23/11 giờ Việt Nam
    });
    afterEach(() => vi.useRealTimers());

    const running = (overrides: Partial<PhaseDetail> = {}) => phase({
      status: 'Running', startDate: '2026-11-10', endDate: '2026-12-07', currentVersion: { number: 1, effectiveDate: '2026-11-10' },
      pendingVersion: null, ...overrides,
    });
    // @ADR-f06b-phien-ban-giao-an-007: tab Tổng quan của phase đã từng chạy có khối "Phiên bản giáo án"; phase Nháp không có
    it('shows the version list on the overview tab of a phase that has run', async () => {
      const s = await setup(running());
      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();

      s.http.expectOne({ method: 'GET', url: `${PHASE}/versions` }).flush([
        { id: 'v1', number: 1, effectiveDate: '2026-11-10', reason: 'Phát hành ban đầu', changes: ['Phát hành ban đầu'], status: 'applied',
          createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-08T09:00:00+07:00' },
      ]);
      await s.render();

      expect(s.q('app-phase-versions h2').textContent?.trim()).toBe('Phiên bản giáo án PPL + Upper đang chạy');
      expect(s.q('app-phase-versions li .text').textContent?.trim()).toBe('Bản 1, hiệu lực 10/11. Phát hành ban đầu, 08/11.');
    });

    it('has no version list for a draft phase', async () => {
      const s = await setup(phase());
      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();

      s.http.expectNone(`${PHASE}/versions`);
      expect(s.q('app-phase-versions')).toBeNull();
    });

    const pending = { id: 'v2', number: 2, effectiveDate: '2026-11-28', reason: 'vai trái mỏi' };
    const notices = (el: HTMLElement) => [...el.querySelectorAll('p.msg[role="status"]')].map((p) => p.textContent?.trim());
    const dateInput = (el: HTMLElement) => el.querySelector('.version-box input[type="date"]') as HTMLInputElement;
    const reasonInput = (el: HTMLElement) => el.querySelector('.version-box textarea') as HTMLTextAreaElement;

    async function versionMode(initial = running()) {
      const s = await setup(initial);
      s.button('Tạo phiên bản mới')!.click();
      s.fixture.detectChanges();
      return s;
    }

    // @ADR-f06b-phien-ban-giao-an-007: chế độ xem — câu trạng thái nêu bản đang áp dụng, nút "Tạo phiên bản mới", vùng sửa tắt, không "Lưu nháp"
    it('shows the version in effect and offers a new version', async () => {
      const s = await setup(running());

      expect(notices(s.el)).toContain('Phase đang chạy, đang áp dụng Bản 1 từ 10/11. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.');
      expect(s.button('Tạo phiên bản mới')?.classList.contains('primary')).toBe(true);
      expect(s.button('Lưu nháp')).toBeUndefined();
      expect(s.field('Tên buổi').matches(':disabled')).toBe(true);
      expect(s.q('.version-box')).toBeNull();
    });

    // @ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009: chế độ soạn —
    // mở sửa mọi tab trừ ngày bắt đầu / số tuần; ngày hiệu lực mặc định ngày mai trong [hôm nay, kết thúc dự kiến]
    it('opens version mode with tomorrow as the default effective date', async () => {
      const s = await versionMode();

      const date = dateInput(s.el);
      expect([date.value, date.min, date.max]).toEqual(['2026-11-24', '2026-11-23', '2026-12-07']);
      expect(s.q('.version-box h2').textContent?.trim()).toBe('Phiên bản mới');
      expect(reasonInput(s.el).maxLength).toBe(500);
      expect(s.field('Tên buổi').matches(':disabled')).toBe(false);
      expect(s.field('Số tuần của phase').matches(':disabled')).toBe(true);
      expect(s.button('Tạo phiên bản mới')).toBeUndefined();
      expect(s.q('a.add-session')).toBeNull();
      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();
      expect([s.q<HTMLInputElement>('#bd').disabled, s.q<HTMLSelectElement>('#tl').disabled, s.q<HTMLInputElement>('#tp').disabled])
        .toEqual([true, true, false]);
    });

    // @BR-f06b-phien-ban-giao-an-010: phase đã quá ngày kết thúc dự kiến → chỉ chọn được hôm nay
    it('only offers today for an overdue running phase', async () => {
      vi.setSystemTime(new Date('2026-12-09T03:00:00Z'));
      const s = await versionMode();

      const date = dateInput(s.el);
      expect([date.value, date.min, date.max]).toEqual(['2026-12-09', '2026-12-09', '2026-12-09']);
    });

    // @BR-f06b-phien-ban-giao-an-001: "Lưu phiên bản" → POST …/versions { version, effectiveDate, reason (đã trim), content }; về chế độ xem với
    // câu "Đã lưu Bản n, hiệu lực từ dd/MM." và nút sửa / huỷ bản chờ
    it('saves a new pending version and returns to view mode', async () => {
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');
      s.type(reasonInput(s.el), ' vai trái mỏi ');

      s.button('Lưu phiên bản')!.click();
      const req = s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` });
      expect(req.request.body).toMatchObject({ version: 'AAAAAAAAB9E=', effectiveDate: '2026-11-24', reason: 'vai trái mỏi' });
      expect(req.request.body.content.sessions[0].exercises[0].sets).toBe(4);
      req.flush(running({ pendingVersion: { ...pending, effectiveDate: '2026-11-24' } }));
      await s.render();

      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã lưu Bản 2, hiệu lực từ 24/11.');
      expect(s.q('.version-box')).toBeNull();
      expect(notices(s.el)).toContain('Bản 2 chờ hiệu lực từ 24/11.');
      expect([s.button('Sửa bản chờ')?.className, s.button('Huỷ bản chờ')?.className]).toEqual(['primary', 'secondary']);
    });

    // @BR-f06b-phien-ban-giao-an-008: hiệu lực hôm nay → "Đã lưu Bản n, đang áp dụng từ hôm nay."
    it('says the version applies from today when the effective date is today', async () => {
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');
      s.type(dateInput(s.el), '2026-11-23');
      s.type(reasonInput(s.el), 'vai trái mỏi');

      s.button('Lưu phiên bản')!.click();
      s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` })
        .flush(running({ currentVersion: { number: 2, effectiveDate: '2026-11-23' } }));
      await s.render();

      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã lưu Bản 2, đang áp dụng từ hôm nay.');
    });

    // @BR-f06b-phien-ban-giao-an-006: chưa ghi lý do → báo ngay, không gửi
    it('asks for a reason before sending', async () => {
      const s = await versionMode();

      s.button('Lưu phiên bản')!.click();
      s.fixture.detectChanges();

      s.http.expectNone(`${PHASE}/versions`);
      expect(s.q('[role="alert"] .msg').textContent?.trim()).toBe('Nhập lý do của phiên bản.');
    });

    // Final review F06b T6-1: ô ngày hiệu lực để trống → câu tiếng Việt, không gửi
    it('asks for an effective date before sending', async () => {
      const s = await versionMode();
      s.type(reasonInput(s.el), 'ghi mốc');
      s.type(dateInput(s.el), '');

      s.button('Lưu phiên bản')!.click();
      s.fixture.detectChanges();

      s.http.expectNone(`${PHASE}/versions`);
      expect(s.q('[role="alert"] .msg').textContent?.trim()).toBe('Chọn ngày hiệu lực.');
    });

    // @BR-f06b-phien-ban-giao-an-027: phase.not_publishable của phiên bản → câu báo + danh sách buổi vi phạm (như Lưu phase Đã lên lịch)
    it('lists the sessions that make a version unpublishable', async () => {
      const s = await versionMode();
      s.type(reasonInput(s.el), 'bỏ buổi đẩy');

      s.button('Lưu phiên bản')!.click();
      s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` }).flush(
        { code: 'phase.not_publishable', title: 'Phase chưa đủ điều kiện phát hành.', issues: [
          { code: 'session_without_exercises', text: 'Buổi chưa có bài: Push.', sessions: ['Push'] }] },
        { status: 400, statusText: 'Bad Request' });
      await s.render();

      expect(s.q('[role="alert"] .msg').textContent?.trim()).toBe('Phase chưa đủ điều kiện phát hành.');
      expect([...s.el.querySelectorAll('ul.issues li')].map((li) => li.textContent?.trim())).toEqual(['Buổi chưa có bài: Push.']);
    });

    // @ADR-f06b-phien-ban-giao-an-007: lỗi server hiện nguyên văn trong role=alert, vẫn ở chế độ soạn
    it('shows the server message of a rejected version', async () => {
      const s = await versionMode();
      s.type(reasonInput(s.el), 'ghi mốc');

      s.button('Lưu phiên bản')!.click();
      s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` }).flush(
        { code: 'phase.version_no_change', title: 'Phiên bản không có thay đổi nào so với phiên bản trước.' },
        { status: 400, statusText: 'Bad Request' });
      await s.render();

      expect(s.q('[role="alert"] .msg').textContent?.trim()).toBe('Phiên bản không có thay đổi nào so với phiên bản trước.');
      expect(s.q('.version-box')).not.toBeNull();
    });

    // @BR-f06b-phien-ban-giao-an-013: sửa bản chờ — nạp nội dung của chính bản chờ, ngày + lý do của nó; lưu bằng PUT …/versions/{id}
    it('edits the pending version from its own content', async () => {
      const s = await setup(running({ pendingVersion: pending }));
      expect(notices(s.el)).toContain('Bản 2 chờ hiệu lực từ 28/11.');

      s.button('Sửa bản chờ')!.click();
      s.http.expectOne({ method: 'GET', url: `${PHASE}/versions/v2` }).flush({
        version: { id: 'v2', number: 2, effectiveDate: '2026-11-28', reason: 'vai trái mỏi', changes: ['Barbell Bench Press: 3 → 4 set'],
          status: 'pending', createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-23T10:40:00+07:00' },
        phase: running({ sessions: [{ ...phase().sessions[0], exercises: [{ ...bench, sets: 4 }, arnold] }, ...phase().sessions.slice(1)] }),
      });
      await s.render();

      expect(s.q('.version-box h2').textContent?.trim()).toBe('Sửa Bản 2');
      expect([dateInput(s.el).value, reasonInput(s.el).value, s.rowValues(0)[1]]).toEqual(['2026-11-28', 'vai trái mỏi', '4']);
      s.choose(s.cell(0, 'Sets'), '5');
      s.button('Lưu phiên bản')!.click();
      const req = s.http.expectOne({ method: 'PUT', url: `${PHASE}/versions/v2` });
      expect(req.request.body).toMatchObject({ effectiveDate: '2026-11-28', reason: 'vai trái mỏi' });
      expect(req.request.body.content.sessions[0].exercises[0].sets).toBe(5);
      req.flush(running({ pendingVersion: pending }));
      await s.render();

      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã lưu Bản 2, hiệu lực từ 28/11.');
    });

    // @BR-f06b-phien-ban-giao-an-014: huỷ bản chờ sau khi xác nhận → POST …/versions/{id}/cancel { version }
    it('cancels the pending version after confirming', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
      const s = await setup(running({ pendingVersion: pending }));

      s.button('Huỷ bản chờ')!.click();

      expect(confirm).toHaveBeenCalledWith('Huỷ Bản 2? Phiên bản này sẽ không được áp dụng.');
      const req = s.http.expectOne({ method: 'POST', url: `${PHASE}/versions/v2/cancel` });
      expect(req.request.body).toEqual({ version: 'AAAAAAAAB9E=' });
      req.flush(running());
      await s.render();
      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã huỷ Bản 2.');
      expect(s.button('Tạo phiên bản mới')).toBeDefined();
    });

    // @ADR-f06b-phien-ban-giao-an-007: "Huỷ" khi còn thay đổi → hỏi như rời màn (unsavedChangesGuard); không đồng ý → ở lại; đồng ý → về bản đang áp dụng
    it('asks before leaving version mode with unsaved changes', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');

      s.button('Huỷ')!.click();
      s.fixture.detectChanges();
      expect(confirm).toHaveBeenCalledWith('Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?');
      expect(s.q('.version-box')).not.toBeNull();

      confirm.mockReturnValue(true);
      s.button('Huỷ')!.click();
      s.fixture.detectChanges();
      expect(s.q('.version-box')).toBeNull();
      expect(s.rowValues(0)[1]).toBe('3');
    });

    // Final review F06b T6-2: chỉ gõ lý do (chưa sửa nội dung) vẫn là thay đổi chưa lưu — "Huỷ" và rời màn đều hỏi
    it('asks before dropping a typed reason, and counts it as unsaved for leaving the page', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
      const s = await versionMode();
      expect(s.component.hasUnsavedChanges()).toBe(false);

      s.type(reasonInput(s.el), 'vai trái mỏi');
      expect(s.component.hasUnsavedChanges()).toBe(true);
      s.button('Huỷ')!.click();
      s.fixture.detectChanges();

      expect(confirm).toHaveBeenCalledWith('Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?');
      expect(reasonInput(s.el).value).toBe('vai trái mỏi');
    });

    // @BR-f06b-phien-ban-giao-an-014: không đồng ý huỷ bản chờ → không gửi gì, bản chờ còn nguyên
    it('keeps the pending version when the coach declines to cancel it', async () => {
      vi.spyOn(window, 'confirm').mockReturnValue(false);
      const s = await setup(running({ pendingVersion: pending }));

      s.button('Huỷ bản chờ')!.click();

      s.http.expectNone({ method: 'POST', url: `${PHASE}/versions/v2/cancel` });
      expect(s.button('Sửa bản chờ')).toBeDefined();
    });

    // NFR-f06b-phien-ban-giao-an-002: lưu phiên bản khi phase đã đổi ở nơi khác → câu xung đột + "Tải lại", vẫn ở chế độ phiên bản
    it('reports a version conflict when saving a version', async () => {
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');
      s.type(reasonInput(s.el), 'vai trái mỏi');

      s.button('Lưu phiên bản')!.click();
      s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` }).flush(
        { code: 'phase.version_conflict', title: 'Phase vừa được cập nhật ở nơi khác.' }, { status: 409, statusText: 'Conflict' });
      await s.render();

      expect(s.el.textContent).toContain('Phase vừa được cập nhật ở nơi khác.');
      expect(s.button('Tải lại')).toBeDefined();
      expect(s.q('.version-box')).not.toBeNull();
    });

    // @BR-f06b-phien-ban-giao-an-005: học viên đã kết thúc coaching → không có nút phiên bản
    it('offers no version actions once the coaching has ended', async () => {
      const s = await setup(running({ pendingVersion: pending }), 'Ended');

      expect(s.button('Tạo phiên bản mới')).toBeUndefined();
      expect(s.button('Sửa bản chờ')).toBeUndefined();
      expect(s.button('Huỷ bản chờ')).toBeUndefined();
    });
  });
});
