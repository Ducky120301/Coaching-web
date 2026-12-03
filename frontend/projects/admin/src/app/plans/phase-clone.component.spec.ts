import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PhaseCloneComponent } from './phase-clone.component';
import { PhaseSearchItem } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const SEARCH = '/api/admin/phases';
const CLONE = '/api/admin/students/s2/phases/clone';

const upper: PhaseSearchItem = {
  phaseId: 'p1', phaseName: 'PPL + Upper', status: 'Draft', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4,
  studentId: 's1', studentName: 'Trần Thu Hà',
};
const cut: PhaseSearchItem = {
  phaseId: 'p2', phaseName: 'Cut 8 tuần', status: 'Ended', startDate: '2026-09-07', endDate: '2026-11-01', weeks: 8,
  studentId: 's3', studentName: 'Lê Minh Khoa',
};
const many = (n: number): PhaseSearchItem[] =>
  Array.from({ length: n }, (_, i) => ({ ...upper, phaseId: `m${i}`, phaseName: `Phase ${i}` }));

describe('PhaseCloneComponent', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  function setup() {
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
    const fixture = TestBed.createComponent(PhaseCloneComponent);
    fixture.componentRef.setInput('studentId', 's2');
    fixture.componentRef.setInput('studentName', 'Phạm Hoàng Quân');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const button = (text: string) =>
      [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const options = () => [...el.querySelectorAll('[role="option"]')] as HTMLElement[];
    const type = (selector: string, value: string) => {
      const input = el.querySelector(selector) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const searchReq = (q: string | null): TestRequest =>
      http.expectOne((r) => r.method === 'GET' && r.url === SEARCH && r.params.get('q') === q);
    return { fixture, http, el, render, button, options, type, searchReq, navigate };
  }

  // @ADR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-001: mở panel là tải ngay mọi phase (từ khoá trống — OQ-03)
  it('loads every phase as soon as it opens and lists them with student, dates, weeks and status', () => {
    const { fixture, el, options, searchReq } = setup();

    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();

    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe('h-clone');
    expect(el.querySelector('#h-clone')?.textContent?.trim()).toBe('Nhân bản phase cũ');
    expect(el.querySelector('.intro')?.textContent?.trim()).toBe(
      'Chọn một phase đã soạn của bất kỳ học viên nào. Bản nhân bản là phase nháp mới của Phạm Hoàng Quân, giữ đủ buổi tập, thực đơn và chỉ tiêu.');
    const search = el.querySelector('input[type="search"]') as HTMLInputElement;
    expect(el.querySelector(`label[for="${search.id}"]`)?.textContent?.trim()).toBe('Tìm theo tên phase hoặc tên học viên');
    expect(search.placeholder).toBe('Vd: PPL, Nguyễn Văn An');
    expect(el.querySelector('[role="listbox"]')?.getAttribute('aria-label')).toBe('Phase nguồn');
    expect(options().map((o) => o.getAttribute('data-phase-id'))).toEqual(['p1', 'p2']);
    expect(options()[0].querySelector('.pname')?.textContent?.trim()).toBe('PPL + Upper');
    expect(options()[0].querySelector('.meta')?.textContent?.trim()).toBe('Trần Thu Hà · 30/11–27/12 · 4 tuần');
    expect(options()[1].querySelector('dbx-status-badge')?.textContent?.trim()).toBe('Đã kết thúc');
    expect(options().every((o) => o.getAttribute('aria-selected') === 'false')).toBe(true);
  });

  // @ADR-f05c-nhan-ban-phase-009: debounce 300 ms
  it('searches 300 ms after typing stops', () => {
    vi.useFakeTimers();
    const { http, type, searchReq } = setup();
    searchReq(null).flush([upper, cut]);

    type('input[type="search"]', 'ngu');
    vi.advanceTimersByTime(299);
    http.expectNone((r) => r.params.get('q') === 'ngu');
    vi.advanceTimersByTime(1);
    searchReq('ngu').flush([]);
  });

  // @ADR-f05c-nhan-ban-phase-009: chỉ lấy phản hồi của từ khoá mới nhất (switchMap huỷ request cũ)
  it('drops the response of an older keyword', () => {
    vi.useFakeTimers();
    const { fixture, type, searchReq, options } = setup();
    searchReq(null).flush([upper, cut]);

    type('input[type="search"]', 'ng');
    vi.advanceTimersByTime(300);
    const older = searchReq('ng');
    type('input[type="search"]', 'nguyen');
    vi.advanceTimersByTime(300);
    const latest = searchReq('nguyen');

    expect(older.cancelled).toBe(true);
    latest.flush([cut]);
    fixture.detectChanges();
    expect(options().map((o) => o.getAttribute('data-phase-id'))).toEqual(['p2']);
  });

  // @ADR-f05c-nhan-ban-phase-005: tối đa 50 dòng + gợi ý thu hẹp
  it('shows only the first 50 phases with a hint to narrow the search', () => {
    const { fixture, el, options, searchReq } = setup();

    searchReq(null).flush(many(51));
    fixture.detectChanges();

    expect(options()).toHaveLength(50);
    expect(el.querySelector('.more')?.textContent?.trim()).toBe('Có 51 phase. Gõ từ khoá để thu hẹp kết quả.');
  });

  it('does not show the hint for 50 phases or fewer', () => {
    const { fixture, el, options, searchReq } = setup();

    searchReq(null).flush(many(50));
    fixture.detectChanges();

    expect(options()).toHaveLength(50);
    expect(el.querySelector('.more')).toBeNull();
  });

  it('shows the empty state', () => {
    const { fixture, el, searchReq } = setup();

    searchReq(null).flush([]);
    fixture.detectChanges();

    expect(el.querySelector('[role="listbox"]')).toBeNull();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Không tìm thấy phase nào.');
  });

  it('offers a reload when the phases cannot be loaded', () => {
    const { fixture, el, button, options, searchReq } = setup();

    searchReq(null).flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const msg = el.querySelector('.msg[role="alert"]');
    expect(msg?.textContent).toContain('Không tải được danh sách phase.');

    button('Tải lại')!.click();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    expect(el.querySelector('.msg')).toBeNull();
    expect(options()).toHaveLength(1);
  });

  // @ADR-f05c-nhan-ban-phase-009: chọn một dòng; "Nhân bản" tắt khi chưa chọn
  it('selects one source phase and only then enables Nhân bản', () => {
    const { fixture, button, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    expect(button('Nhân bản')!.disabled).toBe(true);

    options()[1].click();
    fixture.detectChanges();
    expect(options().map((o) => o.getAttribute('aria-selected'))).toEqual(['false', 'true']);
    expect(options()[1].classList.contains('selected')).toBe(true);
    expect(button('Nhân bản')!.disabled).toBe(false);

    options()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(options().map((o) => o.getAttribute('aria-selected'))).toEqual(['true', 'false']);
  });

  // @BR-f05c-nhan-ban-phase-010 (Task 1) hiển thị: ngày mặc định trống; câu "Phase nháp mới" theo số tuần của nguồn
  it('previews the new draft range once a source and a start date are chosen', () => {
    const { fixture, el, type, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    const start = el.querySelector('input[type="date"]') as HTMLInputElement;
    expect(start.value).toBe('');
    expect(el.querySelector(`label[for="${start.id}"]`)?.textContent?.trim()).toBe('Ngày bắt đầu');

    options()[0].click();
    fixture.detectChanges();
    expect(el.querySelector('.hint')).toBeNull();

    type('input[type="date"]', '2026-12-08');
    expect(el.querySelector('.hint')?.textContent?.trim()).toBe('Phase nháp mới: 08/12–04/01 · 4 tuần');
  });

  // @ADR-f05c-nhan-ban-phase-009: 201 → mở trình soạn phase nháp vừa tạo của học viên đích
  it('clones the selected phase then opens the new draft in the editor', async () => {
    const { fixture, button, type, options, searchReq, http, render, navigate } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');

    button('Nhân bản')!.click();
    fixture.detectChanges();
    expect(button('Nhân bản')!.disabled).toBe(true);
    const req = http.expectOne({ method: 'POST', url: CLONE });
    expect(req.request.body).toEqual({ sourcePhaseId: 'p1', startDate: '2026-12-08' });
    req.flush({ id: 'p-new' }, { status: 201, statusText: 'Created' });
    await render();

    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's2', 'giao-an', 'p-new']);
  });

  // @BR-f05c-nhan-ban-phase-010 (Task 1): không nhập ngày → gửi null, câu báo của server giữ nguyên văn
  it('sends a missing start date as null and shows the server message', async () => {
    const { fixture, el, button, options, searchReq, http, render, navigate } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    fixture.detectChanges();

    button('Nhân bản')!.click();
    const req = http.expectOne({ method: 'POST', url: CLONE });
    expect(req.request.body).toEqual({ sourcePhaseId: 'p1', startDate: null });
    req.flush({ code: 'phase.start_required', title: 'Chọn ngày bắt đầu phase.' }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect(el.querySelector('.msg[role="alert"]')?.textContent?.trim()).toBe('Chọn ngày bắt đầu phase.');
    expect(navigate).not.toHaveBeenCalled();
    expect(button('Nhân bản')!.disabled).toBe(false);
  });

  // @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-012 (Task 1): 409 hiện nguyên văn
  it.each([
    ['phase.overlaps', 'Trùng ngày với phase Cut (01/12–28/12).'],
    ['phase.student_ended', 'Học viên đã kết thúc coaching.'],
  ])('shows the %s conflict verbatim', async (code, title) => {
    const { fixture, el, button, type, options, searchReq, http, render } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');

    button('Nhân bản')!.click();
    http.expectOne({ method: 'POST', url: CLONE }).flush({ code, title }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg[role="alert"]')?.textContent?.trim()).toBe(title);
  });

  it('falls back to a generic message when the server sends no title', async () => {
    const { fixture, el, button, type, options, searchReq, http, render } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');

    button('Nhân bản')!.click();
    http.expectOne({ method: 'POST', url: CLONE }).error(new ProgressEvent('error'));
    await render();

    expect(el.querySelector('.msg[role="alert"]')?.textContent?.trim()).toBe('Không nhân bản được phase. Vui lòng thử lại.');
  });

  it('drops the selection when a new search no longer contains it', () => {
    vi.useFakeTimers();
    const { fixture, button, type, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    options()[0].click();
    fixture.detectChanges();

    type('input[type="search"]', 'cut');
    vi.advanceTimersByTime(300);
    searchReq('cut').flush([cut]);
    fixture.detectChanges();

    expect(options().map((o) => o.getAttribute('aria-selected'))).toEqual(['false']);
    expect(button('Nhân bản')!.disabled).toBe(true);
  });

  // @ADR-f05c-nhan-ban-phase-005: phase đã chọn vẫn có trong kết quả nhưng ngoài 50 dòng đang vẽ → bỏ chọn (không nhân bản phase ẩn)
  it('drops the selection when a new search still returns it but beyond the 50 shown rows', () => {
    vi.useFakeTimers();
    const { fixture, button, type, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    options()[0].click();
    fixture.detectChanges();

    type('input[type="search"]', 'p');
    vi.advanceTimersByTime(300);
    searchReq('p').flush([...many(50), upper]);
    fixture.detectChanges();

    expect(options()).toHaveLength(50);
    expect(options().every((o) => o.getAttribute('aria-selected') === 'false')).toBe(true);
    expect(button('Nhân bản')!.disabled).toBe(true);
  });

  // @ADR-f05c-nhan-ban-phase-009: đang nhân bản thì khoá "Huỷ" — không đóng panel rồi vẫn bị chuyển sang trình soạn
  it('locks Huỷ while cloning and unlocks it after a failure', async () => {
    const { fixture, button, type, options, searchReq, http, render } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');
    expect(button('Huỷ')!.disabled).toBe(false);

    button('Nhân bản')!.click();
    fixture.detectChanges();
    expect(button('Huỷ')!.disabled).toBe(true);

    http.expectOne({ method: 'POST', url: CLONE }).flush({ code: 'phase.overlaps', title: 'Trùng ngày.' }, { status: 409, statusText: 'Conflict' });
    await render();
    expect(button('Huỷ')!.disabled).toBe(false);
  });

  it('emits cancelled on Huỷ', () => {
    const { fixture, button, searchReq } = setup();
    searchReq(null).flush([]);
    const cancelled = vi.fn();
    fixture.componentInstance.cancelled.subscribe(cancelled);

    button('Huỷ')!.click();

    expect(cancelled).toHaveBeenCalledTimes(1);
  });
});
