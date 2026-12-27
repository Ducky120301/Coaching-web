import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { LIBRARY_PICKER_EMPTY, filterOptions, librarySearchKey } from './library-picker.component';
import { PLAN_IMPORT_INVALID_VALUE, PLAN_IMPORT_VALUE_DELAY_MS, PhaseImportComponent } from './phase-import.component';
import { IMPORT_ISSUE_LABEL, ImportIssue, ImportPhase, PlanImportPreview } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const PREVIEW = '/api/admin/students/s1/phase-imports/preview';
const CREATE = '/api/admin/students/s1/phase-imports';

function phase(index: number, name: string, startDate: string | null, endDate: string | null, selected = true): ImportPhase {
  return {
    index, name, weeks: 4, sessionsPerWeek: 5, goal: null, scheduleNote: null, startDate, endDate, selected,
    sessions: [], meals: [], supplements: [], targets: { steps: null, water: null, salt: null },
  };
}

const clean: PlanImportPreview = {
  fileStartDate: '2026-11-10',
  suggestedStartDate: '2026-11-10',
  phases: [phase(0, 'Phase 2: Accumulation 2', '2026-11-10', '2026-12-07'), phase(1, 'Phase 3: Intensification 1', '2026-12-08', '2027-01-04')],
  unmatched: [],
  issues: [],
  violations: [],
};

const repsIssue: ImportIssue = {
  id: 'p0.s1.e0.reps', phase: 0, where: 'Phase 2: Accumulation 2 · Push · A. Incline Chest Press', kind: 'reps', fileValue: '4–6',
  suggestion: '5-6', options: ['5-6', '6-8', '8-10'], unit: null, confirmed: false,
};

describe('PhaseImportComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PhaseImportComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus: 'Active' });
    http.expectOne('/api/admin/exercises').flush([{ id: 'e1', name: 'Incline Chest Press', muscleGroup: 'Ngực', equipment: 'Machine', hasVideo: false, isHidden: false }]);
    http.expectOne('/api/admin/foods').flush([{ id: 'f1', name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: null, carb: null, fat: null, protein: null, isHidden: false }]);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    /** Chọn file → trả request xem trước đầu tiên (chưa flush). */
    const pickFile = (): TestRequest => {
      const input = el.querySelector('#import-plan-file') as HTMLInputElement;
      Object.defineProperty(input, 'files', { configurable: true, value: [new File(['<html></html>'], 'giao-an.html', { type: 'text/html' })] });
      input.dispatchEvent(new Event('change'));
      return http.expectOne({ method: 'POST', url: PREVIEW });
    };
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const decisionsOf = (req: TestRequest) => JSON.parse((req.request.body as FormData).get('decisions') as string);
    /** Mở ô chọn có tìm kiếm của một tên chưa khớp rồi bấm lựa chọn có nhãn `label`. */
    const choose = async (fileName: string, label: string) => {
      (el.querySelector(`button[aria-label="Mục thư viện cho ${fileName}"]`) as HTMLButtonElement).click();
      await render();
      const option = [...el.querySelectorAll('[role="option"]')].find((o) => o.textContent?.trim() === label) as HTMLElement;
      option.click();
      await render();
    };
    return { fixture, http, el, render, pickFile, button, decisionsOf, navigate, choose };
  }

  // @BR-f15-import-giao-an-claude-014: ô chọn mục thư viện có ô tìm ngay trong danh sách (PO bổ sung 2026-12-27)
  it('searches inside the library picker and picks with the keyboard', async () => {
    const { el, http, render, pickFile, decisionsOf } = await setup();
    pickFile().flush({
      ...clean,
      unmatched: [{ key: 'low row|machine', kind: 'exercise', fileName: 'C. Low Row', equipment: 'Machine', reason: 'missing', usages: 4 }],
    });
    await render();

    const trigger = el.querySelector('button[aria-label="Mục thư viện cho C. Low Row"]') as HTMLButtonElement;
    expect(trigger.textContent?.trim()).toBe('— Chọn —');
    trigger.click();
    await render();
    const find = el.querySelector('input[role="combobox"]') as HTMLInputElement;
    const options = () => [...el.querySelectorAll('[role="listbox"] li')].map((o) => o.textContent?.trim());
    expect(options()).toEqual(['Bỏ', 'Incline Chest Press · Machine']);

    find.value = 'leg';
    find.dispatchEvent(new Event('input'));
    await render();
    expect(options()).toEqual(['Bỏ', LIBRARY_PICKER_EMPTY]);

    find.value = 'nguc  press';
    find.dispatchEvent(new Event('input'));
    await render();
    expect(options()).toEqual(['Bỏ', 'Incline Chest Press · Machine']);
    find.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    find.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await render();

    const mapped = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(mapped).exercises).toEqual([{ key: 'low row|machine', exerciseId: 'e1' }]);
    mapped.flush(clean);
    await render();
    expect(el.querySelector('[role="listbox"]')).toBeNull();
    expect((el.querySelector('button[aria-label="Mục thư viện cho C. Low Row"]') as HTMLButtonElement).textContent?.trim())
      .toBe('Incline Chest Press · Machine');
  });

  it('searches without Vietnamese marks, by every word, keeping the chosen and pinned options', () => {
    expect(librarySearchKey('  Đùi   Trước ')).toBe('dui truoc');
    const options = [
      { value: 'drop', label: 'Bỏ' }, { value: 'a', label: 'Leg Extension · Cable' },
      { value: 'b', label: 'Leg Curl · Machine', search: 'Leg Curl Machine Đùi sau' }, { value: 'c', label: 'Ức gà (cân sống)' },
    ];
    const values = (query: string, keep = '') => filterOptions(options, query, keep, ['drop']).map((o) => o.value);
    expect(values('')).toEqual(['drop', 'a', 'b', 'c']);
    expect(values('machine leg')).toEqual(['drop', 'b']);
    expect(values('dui sau')).toEqual(['drop', 'b']);
    expect(values('uc ga')).toEqual(['drop', 'c']);
    expect(values('curl', 'a')).toEqual(['drop', 'a', 'b']);
  });

  // @BR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-008 @ADR-f15-import-giao-an-claude-009: mọi phase chọn sẵn, gợi ý ngày file
  it('selects every phase of the file and suggests the file start date', async () => {
    const { el, render, pickFile, button } = await setup();

    const first = pickFile();
    expect((first.request.body as FormData).has('decisions')).toBe(false);
    first.flush(clean);
    await render();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Import giáo án Claude');
    const boxes = [...el.querySelectorAll('.phases input[type="checkbox"]')] as HTMLInputElement[];
    expect(boxes.map((b) => b.checked)).toEqual([true, true]);
    expect((el.querySelector('#import-start') as HTMLInputElement).value).toBe('2026-11-10');
    expect(el.querySelectorAll('.phases .meta')[1].textContent?.trim()).toBe('4 tuần · 5 buổi/tuần · 08/12–04/01');
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(false);
  });

  // @BR-f15-import-giao-an-claude-009: đổi ngày → server tính lại ngày các phase
  it('asks the server again with the new start date', async () => {
    const { el, http, render, pickFile, decisionsOf } = await setup();
    pickFile().flush(clean);
    await render();

    const date = el.querySelector('#import-start') as HTMLInputElement;
    date.value = '2027-01-04';
    date.dispatchEvent(new Event('change'));
    const again = http.expectOne({ method: 'POST', url: PREVIEW });

    expect(decisionsOf(again)).toEqual({ phases: [0, 1], startDate: '2027-01-04', exercises: [], foods: [], confirmations: [] });
    again.flush(clean);
  });

  // @BR-f15-import-giao-an-claude-014 @BR-f15-import-giao-an-claude-017 @BR-f15-import-giao-an-claude-029: còn tên chưa khớp / giá trị
  // chưa xác nhận thì không tạo được; xử lý xong → gửi quyết định, tạo, về danh sách phase kèm câu báo
  it('keeps "Tạo" disabled until names are handled and values confirmed, then creates and goes back', async () => {
    const { el, http, render, pickFile, button, decisionsOf, navigate, choose } = await setup();
    pickFile().flush({
      ...clean,
      unmatched: [{ key: 'uc ga da nau chin', kind: 'food', fileName: 'Ức gà đã nấu chín', equipment: null, reason: 'missing', usages: 2 }],
      issues: [repsIssue],
    });
    await render();

    expect(button('Tạo 2 phase nháp')?.disabled).toBe(true);
    expect(el.querySelector('.remaining')?.textContent?.trim()).toBe('Còn 1 tên chưa khớp, 1 giá trị chưa xác nhận.');

    await choose('Ức gà đã nấu chín', 'Ức gà (cân sống)');
    const mapped = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(mapped).foods).toEqual([{ key: 'uc ga da nau chin', foodId: 'f1' }]);
    mapped.flush({ ...clean, issues: [repsIssue] });
    await render();

    expect(el.querySelector('button[aria-label="Mục thư viện cho Ức gà đã nấu chín"]')?.textContent?.trim()).toBe('Ức gà (cân sống)');
    (el.querySelector('.issue input[type="checkbox"]') as HTMLInputElement).click();
    const confirmedReq = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(confirmedReq).confirmations).toEqual([{ id: 'p0.s1.e0.reps', value: '5-6' }]);
    confirmedReq.flush({ ...clean, issues: [{ ...repsIssue, confirmed: true }] });
    await render();
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(false);

    button('Tạo 2 phase nháp')!.click();
    const created = http.expectOne({ method: 'POST', url: CREATE });
    expect(decisionsOf(created)).toEqual({
      phases: [0, 1], startDate: '2026-11-10', exercises: [], foods: [{ key: 'uc ga da nau chin', foodId: 'f1' }],
      confirmations: [{ id: 'p0.s1.e0.reps', value: '5-6' }],
    });
    created.flush({ phaseIds: ['n1', 'n2'] }, { status: 201, statusText: 'Created' });
    await render();

    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's1', 'giao-an'], { state: { notice: 'Đã tạo 2 phase nháp' } });
  });

  // @BR-f15-import-giao-an-claude-030: lúc tạo bị từ chối vì mục thư viện đã ẩn → liệt kê đủ mọi mục
  it('lists every library item that is no longer available when creating is rejected', async () => {
    const { el, http, render, pickFile, button } = await setup();
    pickFile().flush(clean);
    await render();

    button('Tạo 2 phase nháp')!.click();
    http.expectOne({ method: 'POST', url: CREATE }).flush({
      code: 'planimport.library_changed', title: 'Có bài tập hoặc thực phẩm không còn trong thư viện.',
      items: [{ kind: 'exercise', name: 'Rack Pull' }, { kind: 'food', name: 'Cơm trắng' }],
    }, { status: 400, statusText: 'Bad Request' });
    await render();

    const alert = el.querySelector('.create-error') as HTMLElement;
    expect(alert.getAttribute('role')).toBe('alert');
    expect(alert.querySelector('p')?.textContent?.trim()).toBe('Có bài tập hoặc thực phẩm không còn trong thư viện.');
    expect([...alert.querySelectorAll('li')].map((li) => li.textContent?.trim())).toEqual([
      'Bài tập "Rack Pull" không còn trong thư viện.', 'Thực phẩm "Cơm trắng" không còn trong thư viện.',
    ]);
  });

  // @BR-f15-import-giao-an-claude-001 NFR-f15-import-giao-an-claude-001: lý do từ chối file hiện như chữ thường
  it('shows why the file is rejected', async () => {
    const { el, render, pickFile } = await setup();

    pickFile().flush({ code: 'planimport.file_invalid', title: 'Không phải file giáo án Claude.' }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect(el.querySelector('.file-error')?.textContent?.trim()).toBe('Không phải file giáo án Claude.');
    expect(el.querySelector('.phases')).toBeNull();
  });

  // @BR-f15-import-giao-an-claude-029: 400 unresolved → liệt kê đủ từng tên chưa khớp và từng giá trị chưa xác nhận
  it('lists every unmatched name and pending value when creating is rejected as unresolved', async () => {
    const { el, http, render, pickFile, button, choose } = await setup();
    pickFile().flush({
      ...clean,
      unmatched: [{ key: 'k1', kind: 'food', fileName: 'Ức gà đã nấu chín', equipment: null, reason: 'missing', usages: 2 }],
      issues: [repsIssue],
    });
    await render();
    await choose('Ức gà đã nấu chín', 'Bỏ');
    http.expectOne({ method: 'POST', url: PREVIEW }).flush({ ...clean, issues: [repsIssue] });
    await render();
    (el.querySelector('.issue input[type="checkbox"]') as HTMLInputElement).click();
    http.expectOne({ method: 'POST', url: PREVIEW }).flush({ ...clean, issues: [{ ...repsIssue, confirmed: true }] });
    await render();

    button('Tạo 2 phase nháp')!.click();
    http.expectOne({ method: 'POST', url: CREATE }).flush({
      code: 'planimport.unresolved', title: 'Còn tên chưa khớp thư viện hoặc giá trị chưa xác nhận.', unmatched: ['k1', 'k2'], pending: ['p0.s1.e0.reps', 'zz'],
    }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect([...el.querySelectorAll('.create-error li')].map((li) => li.textContent?.trim())).toEqual([
      'Chưa khớp thư viện: Ức gà đã nấu chín', 'Chưa khớp thư viện: k2',
      `Chưa xác nhận: ${repsIssue.where} — ${IMPORT_ISSUE_LABEL.reps}`, 'Chưa xác nhận: zz',
    ]);
  });

  it('names the kind of library item and the phase of each violation', async () => {
    const { el, http, render, pickFile, button } = await setup();
    pickFile().flush(clean);
    await render();
    button('Tạo 2 phase nháp')!.click();
    http.expectOne({ method: 'POST', url: CREATE }).flush({
      code: 'planimport.library_changed', title: 't', items: [{ kind: 'exercise', name: 'Rack Pull' }, { kind: 'food', name: 'Cơm trắng' }],
    }, { status: 400, statusText: 'Bad Request' });
    await render();
    expect([...el.querySelectorAll('.create-error li')].map((li) => li.textContent?.trim())).toEqual([
      'Bài tập "Rack Pull" không còn trong thư viện.', 'Thực phẩm "Cơm trắng" không còn trong thư viện.',
    ]);

    button('Tạo 2 phase nháp')!.click();
    http.expectOne({ method: 'POST', url: CREATE }).flush({
      code: 'planimport.invalid_content', title: 't', violations: [{ phase: 1, field: 'x', code: 'c', message: 'Thiếu buổi tập.' }],
    }, { status: 400, statusText: 'Bad Request' });
    await render();
    expect([...el.querySelectorAll('.create-error li')].map((li) => li.textContent?.trim())).toEqual(['Phase 3: Intensification 1: Thiếu buổi tập.']);
  });

  // Phản hồi xem trước cũ đến muộn không được ghi đè bản mới hơn
  it('ignores a preview response that is not the latest request', async () => {
    const { el, http, render, pickFile } = await setup();
    pickFile().flush(clean);
    await render();
    const date = el.querySelector('#import-start') as HTMLInputElement;
    date.value = '2027-01-04';
    date.dispatchEvent(new Event('change'));
    const older = http.expectOne({ method: 'POST', url: PREVIEW });
    date.value = '2027-02-01';
    date.dispatchEvent(new Event('change'));
    const newer = http.expectOne({ method: 'POST', url: PREVIEW });

    newer.flush({ ...clean, phases: [phase(0, 'Mới', '2027-02-01', '2027-02-28'), phase(1, 'Mới 2', '2027-03-01', '2027-03-28')] });
    await render();
    older.flush({ ...clean, phases: [phase(0, 'Cũ', '2027-01-04', '2027-01-31'), phase(1, 'Cũ 2', '2027-02-01', '2027-02-28')] });
    await render();

    expect([...el.querySelectorAll('.phases .check span')].map((x) => x.textContent?.trim())).toEqual(['Mới', 'Mới 2']);
  });

  it('drops the in-flight preview of the old file when another file is chosen', async () => {
    const { el, render, pickFile } = await setup();
    const old = pickFile();
    pickFile(); // chọn file khác khi file cũ chưa trả về
    old.flush({ ...clean, phases: [phase(0, 'File cũ', null, null)] });
    await render();
    expect(el.querySelector('.phases')).toBeNull();
  });

  // @BR-f15-import-giao-an-claude-006: bỏ chọn hết phase → không gửi xem trước phases: [], nêu lý do
  it('does not ask the server with no phase selected and says why', async () => {
    const { el, http, render, pickFile, button } = await setup();
    pickFile().flush(clean);
    await render();
    const boxes = [...el.querySelectorAll('.phases input[type="checkbox"]')] as HTMLInputElement[];
    boxes[0].click();
    http.expectOne({ method: 'POST', url: PREVIEW }).flush({ ...clean, phases: [phase(0, 'Phase 2: Accumulation 2', null, null, false), phase(1, 'Phase 3: Intensification 1', '2026-11-10', '2026-12-07')] });
    await render();
    boxes[1].click();
    await render();

    http.expectNone({ method: 'POST', url: PREVIEW });
    expect(el.querySelector('.remaining')?.textContent?.trim()).toBe('Chọn ít nhất một phase.');
    expect(button('Tạo 0 phase nháp')?.disabled).toBe(true);
  });

  it('blocks creating after a failed refresh until a preview succeeds', async () => {
    const { el, http, render, pickFile, button } = await setup();
    pickFile().flush(clean);
    await render();
    const date = el.querySelector('#import-start') as HTMLInputElement;
    date.value = '2027-01-04';
    date.dispatchEvent(new Event('change'));
    http.expectOne({ method: 'POST', url: PREVIEW }).flush({ code: 'x', title: 'Lỗi tạm' }, { status: 500, statusText: 'Server Error' });
    await render();
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(true);

    date.value = '2027-01-05';
    date.dispatchEvent(new Event('change'));
    http.expectOne({ method: 'POST', url: PREVIEW }).flush(clean);
    await render();
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(false);
  });

  it('resets the file input so the same file can be chosen again', async () => {
    const { el, pickFile } = await setup();
    const input = el.querySelector('#import-plan-file') as HTMLInputElement;
    const setValue = vi.fn();
    Object.defineProperty(input, 'value', { set: setValue, get: () => '' });
    pickFile();
    expect(setValue).toHaveBeenCalledWith('');
  });

  it('gives each confirm checkbox a name that ties it to its issue', async () => {
    const { el, render, pickFile } = await setup();
    pickFile().flush({ ...clean, issues: [repsIssue] });
    await render();
    expect(el.querySelector('.issue input[type="checkbox"]')?.getAttribute('aria-label')).toBe(`Đã xác nhận — ${IMPORT_ISSUE_LABEL.reps} — ${repsIssue.where}`);
    expect(el.querySelector('.remaining')?.id).toBe('import-remaining');
  });

  it('explains that an ended student cannot import', async () => {
    const { el, render, pickFile } = await setup();
    pickFile().flush({ code: 'phase.student_ended', title: 'Học viên đã kết thúc coaching.' }, { status: 409, statusText: 'Conflict' });
    await render();
    expect(el.querySelector('.file-error')?.textContent?.trim()).toBe('Học viên đã kết thúc coaching, không import được.');
  });

  // @BR-f15-import-giao-an-claude-006: xem trước [1] còn bay khi bỏ nốt phase cuối → không được tích lại phase vừa bỏ
  it('ignores an in-flight preview after the last phase is unticked', async () => {
    const { el, http, render, pickFile } = await setup();
    pickFile().flush(clean);
    await render();
    const boxes = [...el.querySelectorAll('.phases input[type="checkbox"]')] as HTMLInputElement[];
    boxes[0].click();
    const pending = http.expectOne({ method: 'POST', url: PREVIEW });
    boxes[1].click();
    await render();

    pending.flush({ ...clean, phases: [phase(0, 'Phase 2: Accumulation 2', null, null, false), phase(1, 'Phase 3: Intensification 1', '2026-11-10', '2026-12-07')] });
    await render();

    expect([...el.querySelectorAll('.phases input[type="checkbox"]')].map((b) => (b as HTMLInputElement).checked)).toEqual([false, false]);
    expect(el.querySelector('.remaining')?.textContent?.trim()).toBe('Chọn ít nhất một phase.');
  });
  // @BR-f15-import-giao-an-claude-019 @BR-f15-import-giao-an-claude-029: xác nhận → hỏi lại server; giá trị server không nhận ("0") vẫn tính là
  // chưa xác nhận, báo "Giá trị không hợp lệ"; sửa giá trị → hỏi lại server (trễ một nhịp) rồi mới cho tạo
  it('relies on the server verdict for confirmed values and flags an invalid one', async () => {
    const { el, http, render, pickFile, button, decisionsOf } = await setup();
    const qty: ImportIssue = {
      id: 'p0.m1.i0.qty', phase: 0, where: 'Phase 2: Accumulation 2 · Meal 1 · Cơm trắng', kind: 'quantity', fileValue: '1 bát',
      suggestion: null, options: null, unit: 'Gram', confirmed: false,
    };
    pickFile().flush({ ...clean, issues: [qty] });
    await render();

    const amount = el.querySelector('.issue input[type="number"]') as HTMLInputElement;
    amount.value = '0';
    amount.dispatchEvent(new Event('input'));
    (el.querySelector('.issue input[type="checkbox"]') as HTMLInputElement).click();
    const checked = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(checked).confirmations).toEqual([{ id: qty.id, value: '0' }]);
    checked.flush({ ...clean, issues: [qty] });
    await render();

    expect(button('Tạo 2 phase nháp')?.disabled).toBe(true);
    expect(el.querySelector('.remaining')?.textContent?.trim()).toBe('Còn 1 giá trị chưa xác nhận.');
    expect(el.querySelector('.issue .invalid')?.textContent?.trim()).toBe(PLAN_IMPORT_INVALID_VALUE);

    amount.value = '85';
    amount.dispatchEvent(new Event('input'));
    await render();
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(true);
    await new Promise((resolve) => setTimeout(resolve, PLAN_IMPORT_VALUE_DELAY_MS + 20));
    const fixed = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(fixed).confirmations).toEqual([{ id: qty.id, value: '85' }]);
    fixed.flush({ ...clean, issues: [{ ...qty, confirmed: true }] });
    await render();

    expect(button('Tạo 2 phase nháp')?.disabled).toBe(false);
    expect(el.querySelector('.issue .invalid')).toBeNull();
  });

  // @BR-f15-import-giao-an-claude-028: giờ bữa không đọc được → ô nhập giờ "HH:mm" (để trống = bữa không giờ)
  it('asks for an unreadable meal time as HH:mm', async () => {
    const { el, render, pickFile } = await setup();
    const time: ImportIssue = {
      id: 'p0.m1.start', phase: 0, where: 'Phase 2: Accumulation 2 · Meal 1', kind: 'time', fileValue: 'sáng',
      suggestion: null, options: null, unit: null, confirmed: false,
    };
    pickFile().flush({ ...clean, issues: [time] });
    await render();

    expect(IMPORT_ISSUE_LABEL.time).toBe('Giờ ăn');
    expect(el.querySelector('.issue .where')?.textContent?.trim()).toBe('Phase 2: Accumulation 2 · Meal 1 — Giờ ăn: sáng');
    const input = el.querySelector('.issue input[type="text"]') as HTMLInputElement;
    expect(input.placeholder).toBe('HH:mm');
  });
});
