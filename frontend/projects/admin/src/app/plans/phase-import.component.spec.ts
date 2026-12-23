import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PhaseImportComponent } from './phase-import.component';
import { ImportIssue, ImportPhase, PlanImportPreview } from './plan.models';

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
      Object.defineProperty(input, 'files', { value: [new File(['<html></html>'], 'giao-an.html', { type: 'text/html' })] });
      input.dispatchEvent(new Event('change'));
      return http.expectOne({ method: 'POST', url: PREVIEW });
    };
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const decisionsOf = (req: TestRequest) => JSON.parse((req.request.body as FormData).get('decisions') as string);
    return { fixture, http, el, render, pickFile, button, decisionsOf, navigate };
  }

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
    const { el, http, render, pickFile, button, decisionsOf, navigate } = await setup();
    pickFile().flush({
      ...clean,
      unmatched: [{ key: 'uc ga da nau chin', kind: 'food', fileName: 'Ức gà đã nấu chín', equipment: null, reason: 'missing', usages: 2 }],
      issues: [repsIssue],
    });
    await render();

    expect(button('Tạo 2 phase nháp')?.disabled).toBe(true);
    expect(el.querySelector('.remaining')?.textContent?.trim()).toBe('Còn 1 tên chưa khớp, 1 giá trị chưa xác nhận.');

    const pick = el.querySelector('select[aria-label="Mục thư viện cho Ức gà đã nấu chín"]') as HTMLSelectElement;
    pick.value = 'f1';
    pick.dispatchEvent(new Event('change'));
    const mapped = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(mapped).foods).toEqual([{ key: 'uc ga da nau chin', foodId: 'f1' }]);
    mapped.flush({ ...clean, issues: [repsIssue] });
    await render();

    expect(el.querySelector('select[aria-label="Mục thư viện cho Ức gà đã nấu chín"]')).not.toBeNull();
    (el.querySelector('.issue input[type="checkbox"]') as HTMLInputElement).click();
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
      '"Rack Pull" không còn trong thư viện.', '"Cơm trắng" không còn trong thư viện.',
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
});
