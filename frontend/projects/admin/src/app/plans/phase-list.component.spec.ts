import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { CoachingStatus } from '../students/student.models';
import { PhaseListComponent } from './phase-list.component';
import { PhaseListItem } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const LIST = '/api/admin/students/s1/phases';
const SEARCH = '/api/admin/phases';

const draft: PhaseListItem = { id: 'p1', name: 'PPL + Upper', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, status: 'Draft' };
const draft2: PhaseListItem = { id: 'p2', name: 'Cut', startDate: '2026-12-28', endDate: '2027-02-21', weeks: 8, status: 'Draft' };

describe('PhaseListComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(phases: PhaseListItem[] = [draft, draft2], coachingStatus: CoachingStatus = 'Active') {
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
    const fixture = TestBed.createComponent(PhaseListComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(LIST).flush(phases);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const fill = (selector: string, value: string) => {
      const c = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
      c.value = value;
      c.dispatchEvent(new Event(c instanceof HTMLSelectElement ? 'change' : 'input'));
      fixture.detectChanges();
    };
    return { fixture, http, el, render, button, fill, navigate };
  }

  it('lists the phases with date range, weeks and the draft label', async () => {
    const { el } = await setup();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Giáo án');
    expect(el.querySelector('.lead')?.textContent?.trim()).toBe('Giáo án của Phạm Hoàng Quân.');
    expect(el.querySelector('.crumbs a')?.textContent?.trim()).toBe('Phạm Hoàng Quân');
    const rows = [...el.querySelectorAll('li.phase')];
    expect(rows.map((r) => r.querySelector('a')?.textContent?.trim())).toEqual(['PPL + Upper', 'Cut']);
    expect(rows[0].querySelector('a')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1');
    expect(rows[0].querySelector('.meta')?.textContent?.trim()).toBe('30/11–27/12 · 4 tuần');
    expect(rows[1].querySelector('.meta')?.textContent?.trim()).toBe('28/12–21/02 · 8 tuần');
    expect(rows[0].querySelector('dbx-status-badge')?.textContent?.trim()).toBe('Nháp');
  });

  it('shows the empty state when the student has no phase', async () => {
    const { el } = await setup([]);

    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có phase nào. Bấm Tạo phase mới để bắt đầu.');
  });

  // @BR-f05a-phase-buoi-tap-002: phase mới là Nháp → vào Soạn phase
  it('creates a phase from the inline form then opens the editor', async () => {
    const { el, http, button, fill, render, navigate } = await setup();

    button('Tạo phase mới')!.click();
    await render();
    expect(el.querySelector('form h2')?.textContent?.trim()).toBe('Phase mới');
    expect(button('Tạo phase mới')).toBeUndefined();
    fill('#np-name', '  Phase 3  ');
    fill('#np-start', '2027-03-01');
    fill('#np-weeks', '6');
    fill('#np-n', '5');
    el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));

    const req = http.expectOne({ method: 'POST', url: LIST });
    expect(req.request.body).toEqual({ name: 'Phase 3', startDate: '2027-03-01', weeks: 6, sessionsPerWeek: 5, goal: null, scheduleNote: null });
    req.flush({ id: 'p9' });
    await render();
    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's1', 'giao-an', 'p9']);
  });

  // @BR-f05a-phase-buoi-tap-008: câu báo của server giữ nguyên
  it('keeps the form open with the server message when creating fails', async () => {
    const { el, http, button, fill, render, navigate } = await setup();
    button('Tạo phase mới')!.click();
    await render();
    fill('#np-name', 'Phase 3');

    el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    http.expectOne({ method: 'POST', url: LIST }).flush(
      { code: 'phase.overlaps', title: 'Trùng ngày với phase Phase 1 (30/11–27/12).' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();

    expect(el.querySelector('form [role="alert"]')?.textContent?.trim()).toBe('Trùng ngày với phase Phase 1 (30/11–27/12).');
    expect(navigate).not.toHaveBeenCalled();
    button('Huỷ')!.click();
    await render();
    expect(el.querySelector('form')).toBeNull();
  });

  // @BR-f05a-phase-buoi-tap-030
  it('deletes a draft after confirmation and reloads the list', async () => {
    const { el, http, button, render } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    button('Xoá phase')!.click();
    expect(confirm).toHaveBeenCalledWith('Xoá phase nháp "PPL + Upper"? Không hoàn tác được.');
    http.expectNone({ method: 'DELETE' });

    button('Xoá phase')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/admin/phases/p1' }).flush(null, { status: 204, statusText: 'No Content' });
    await render();
    http.expectOne(LIST).flush([draft2]);
    await render();

    expect(el.querySelector('.msg.ok')?.textContent?.trim()).toBe('Đã xoá phase PPL + Upper.');
    expect([...el.querySelectorAll('li.phase a')].map((a) => a.textContent?.trim())).toEqual(['Cut']);
  });

  it('labels each delete button with its phase and announces a failed delete as an alert', async () => {
    const { el, http, button, render } = await setup();
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    expect([...el.querySelectorAll('button.danger')].map((b) => b.getAttribute('aria-label'))).toEqual(['Xoá phase PPL + Upper', 'Xoá phase Cut']);
    expect(el.querySelector('.msg.ok')).toBeNull();

    button('Xoá phase')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/admin/phases/p1' }).flush({ title: 'Phase đã được phát hành.' }, { status: 409, statusText: 'Conflict' });
    await render();
    http.expectOne(LIST).flush([draft, draft2]);
    await render();

    const msg = el.querySelector('p.msg[role="alert"]');
    expect(msg?.textContent?.trim()).toBe('Phase đã được phát hành.');
  });

  // @BR-f05a-phase-buoi-tap-031
  it('is read-only for a student whose coaching has ended', async () => {
    const { el, button } = await setup([draft], 'Ended');

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.');
    expect(button('Tạo phase mới')).toBeUndefined();
    expect(button('Xoá phase')).toBeUndefined();
    expect(el.querySelector('li.phase a')).not.toBeNull();
  });

  it('offers a reload when the list cannot be loaded', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseListComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(LIST).flush('boom', { status: 500, statusText: 'Server Error' });
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus: 'Active' });
    await settle();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Không tải được giáo án.');
    ([...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Tải lại') as HTMLButtonElement).click();
    http.expectOne(LIST).flush([draft]);
    await settle();
    fixture.detectChanges();
    expect(el.querySelectorAll('li.phase').length).toBe(1);
  });

  // @ADR-f05c-nhan-ban-phase-009: nút "Nhân bản phase cũ" đứng sau "Tạo phase mới"
  it('offers Nhân bản phase cũ next to Tạo phase mới', async () => {
    const { el } = await setup();

    const actions = [...el.querySelectorAll('.head-actions button')].map((b) => b.textContent?.trim());
    expect(actions).toEqual(['Tạo phase mới', 'Nhân bản phase cũ']);
    expect(el.querySelector('.head-actions button.secondary')?.textContent?.trim()).toBe('Nhân bản phase cũ');
  });

  // @ADR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-006 (Task 1): học viên đích đã kết thúc coaching → không có lối vào
  it('hides Nhân bản phase cũ for a student whose coaching has ended', async () => {
    const { button } = await setup([draft], 'Ended');

    expect(button('Nhân bản phase cũ')).toBeUndefined();
  });

  // @ADR-f05c-nhan-ban-phase-009: mở panel nhân bản cho đúng học viên đích; hai panel không mở cùng lúc
  it('opens the clone panel for this student and never together with the new phase form', async () => {
    const { el, http, button, render } = await setup();

    button('Nhân bản phase cũ')!.click();
    await render();
    http.expectOne((r) => r.method === 'GET' && r.url === SEARCH).flush([]);
    await render();
    expect(el.querySelector('app-phase-clone #h-clone')?.textContent?.trim()).toBe('Nhân bản phase cũ');
    expect(el.querySelector('app-phase-clone .intro')?.textContent).toContain('phase nháp mới của Phạm Hoàng Quân');
    expect(el.querySelector('form')).toBeNull();
    expect(button('Tạo phase mới')).toBeUndefined();
    expect(button('Nhân bản phase cũ')).toBeUndefined();

    button('Huỷ')!.click();
    await render();
    expect(el.querySelector('app-phase-clone')).toBeNull();

    button('Tạo phase mới')!.click();
    await render();
    expect(el.querySelector('form h2')?.textContent?.trim()).toBe('Phase mới');
    expect(el.querySelector('app-phase-clone')).toBeNull();
    expect(button('Nhân bản phase cũ')).toBeUndefined();

    button('Huỷ')!.click();
    await render();
    button('Nhân bản phase cũ')!.click();
    await render();
    http.expectOne((r) => r.method === 'GET' && r.url === SEARCH).flush([]);
    await render();
    expect(el.querySelector('form')).toBeNull();
    expect(el.querySelector('app-phase-clone')).not.toBeNull();
  });
  // @ADR-f10-chuyen-phase-006 (tech-design §3 UI): không còn panel kết thúc — dòng phase sống / đã kết thúc dẫn tới màn AD07
  describe('tổng kết phase', () => {
    const running: PhaseListItem = { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running' };
    const paused: PhaseListItem = { id: 'p4', name: 'Phase 4', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Paused' };
    const ended: PhaseListItem = {
      id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended', endedOn: '2026-11-05',
    };

    // @BR-f06a-phat-hanh-vong-doi-020 SA-02 (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te): dòng phase Kết thúc ghi khoảng thực tế
    // (bắt đầu → ngày kết thúc thực tế) và số tuần đã chạy, không còn khoảng/số tuần dự kiến
    it('shows the actual range and weeks of an ended phase', async () => {
      const early: PhaseListItem = {
        id: 'p5', name: 'Phase 5', startDate: '2026-12-05', endDate: '2027-01-01', weeks: 4, status: 'Ended', endedOn: '2026-12-10', endedWeeks: 1,
      };
      const { el } = await setup([{ ...ended, endedWeeks: 4 }, early, running]);

      const metas = el.querySelectorAll('li.phase .meta');
      expect(metas[0].textContent?.trim()).toBe('13/10–05/11 · 4 tuần');
      expect(metas[1].textContent?.trim()).toBe('05/12–10/12 · 1 tuần');
      expect(metas[2].textContent?.trim()).toBe('10/11–07/12 · 4 tuần');
    });

    it('links live and ended phases to the summary screen', async () => {
      const { el } = await setup([ended, running, draft]);

      const rows = [...el.querySelectorAll('li.phase')];
      expect(rows.map((r) => r.querySelector('a.end')?.getAttribute('href') ?? null))
        .toEqual(['/hoc-vien/s1/giao-an/p1/tong-ket', '/hoc-vien/s1/giao-an/p2/tong-ket', null]);
      expect(rows.map((r) => r.querySelector('a.end')?.textContent?.trim() ?? null)).toEqual(['Xem tổng kết', 'Tổng kết và chuyển phase', null]);
      expect(el.querySelector('app-phase-end-panel')).toBeNull();
    });

    // @ADR-f10-chuyen-phase-001: badge "Tạm dừng" (nền --pausedBg)
    it('labels a paused phase Tạm dừng and links it to the summary', async () => {
      const { el } = await setup([paused]);

      expect(el.querySelector('li.phase dbx-status-badge')?.textContent?.trim()).toBe('Tạm dừng');
      expect(el.querySelector('li.phase a.end')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p4/tong-ket');
    });
  });

  // @ADR-f15-import-giao-an-claude-009: nút thứ ba "Import file Claude" mở trang import
  it('links "Import file Claude" to the import page', async () => {
    const { el } = await setup();

    const link = [...el.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Import file Claude');
    expect(link?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/import');
  });

  // @BR-f15-import-giao-an-claude-005: học viên đã kết thúc coaching → không có nút import (như hai nút kia)
  it('hides "Import file Claude" when the student has ended coaching', async () => {
    const { el } = await setup([draft], 'Ended');

    expect([...el.querySelectorAll('a')].some((a) => a.textContent?.trim() === 'Import file Claude')).toBe(false);
  });

  // @BR-f15-import-giao-an-claude-007: câu báo do trang import chuyển sang, F5 không hiện lại
  it('shows the notice handed over by the import page once', async () => {
    history.replaceState({ notice: 'Đã tạo 2 phase nháp' }, '');

    const { el } = await setup();

    expect(el.querySelector('.msg.ok')?.textContent?.trim()).toBe('Đã tạo 2 phase nháp');
    expect((history.state as { notice?: unknown } | null)?.notice).toBeUndefined();
  });

  // @BR-f15-import-giao-an-claude-007: câu báo đi theo state của lần điều hướng hiện tại
  it('reads the notice from the current navigation state', async () => {
    history.replaceState(null, '');
    const spy = vi.spyOn(Router.prototype, 'getCurrentNavigation').mockReturnValue({ extras: { state: { notice: 'Đã tạo 3 phase nháp' } } } as never);

    const { el } = await setup();

    expect(spy).toHaveBeenCalled();
    expect(el.querySelector('.msg.ok')?.textContent?.trim()).toBe('Đã tạo 3 phase nháp');
  });
});
