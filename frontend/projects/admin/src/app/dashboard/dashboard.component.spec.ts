import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { DashboardGroupsStore } from './dashboard-groups.store';
import { DashboardComponent } from './dashboard.component';
import { Dashboard } from './dashboard.models';

const DATA: Dashboard = {
  today: '2026-11-23',
  groups: [
    { key: 'all', count: 2 }, { key: 'review', count: 1 }, { key: 'overdue', count: 0 }, { key: 'missing', count: 1 },
    { key: 'ending', count: 1 }, { key: 'noNext', count: 1 }, { key: 'pending', count: 0 },
  ],
  rows: [
    {
      studentId: 'a', fullName: 'Hoàng Minh Đức', email: 'duc.hoang@gmail.com', status: 'active', coachingStatus: 'Active', accountStatus: 'Activated',
      phase: { id: 'p2', name: 'Phase 2: Accumulation 2', status: 'Running', startDate: '2026-11-10', endDate: '2026-12-07', week: 2, weeks: 4 },
      position: { kind: 'week', week: 2, weeks: 4, from: '2026-11-17', to: '2026-11-23', date: null, days: null },
      tasks: [{ kind: 'review', weeks: [2], days: null, sessions: null, nextPhase: null, review: { phaseId: 'p2', week: 2 } }],
      lastActivity: { kind: 'review', week: 2, session: null, at: '2026-11-23T00:30:00+00:00' },
    },
    {
      studentId: 'b', fullName: 'Nguyễn Thu Trang', email: 'trang.nt@gmail.com', status: 'pending', coachingStatus: 'Active',
      accountStatus: 'PendingActivation',
      phase: { id: 'p1', name: 'Phase 1: Foundation', status: 'Running', startDate: '2026-11-02', endDate: '2026-11-29', week: 4, weeks: 4 },
      position: { kind: 'lastWeek', week: 4, weeks: 4, from: null, to: null, date: '2026-11-29', days: null },
      tasks: [
        { kind: 'missingCheckIn', weeks: null, days: 1, sessions: null, nextPhase: null },
        { kind: 'ending', weeks: null, days: null, sessions: null, nextPhase: null },
        { kind: 'noNext', weeks: null, days: null, sessions: null, nextPhase: null },
      ],
      lastActivity: null,
    },
  ],
};

describe('DashboardComponent', () => {
  afterEach(() => vi.useRealTimers());

  function providers() {
    return [
      { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
      { provide: CLIENT_APP, useValue: 'admin' },
      provideRouter([{ path: 'dashboard', component: DashboardComponent }]),
      provideHttpClient(),
      provideHttpClientTesting(),
    ];
  }

  function setup() {
    TestBed.configureTestingModule({ providers: providers() });
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();
    return { fixture, http: TestBed.inject(HttpTestingController), el: fixture.nativeElement as HTMLElement };
  }

  const rows = (el: HTMLElement) => [...el.querySelectorAll('tbody tr')].map((tr) => tr.textContent ?? '');

  // @ADR-f08-dashboard-tien-do-006 @BR-f08-dashboard-tien-do-010 @BR-f08-dashboard-tien-do-016 @BR-f08-dashboard-tien-do-017
  it('shows the date, the title and one row per student with status, phase position, tasks, last activity and action', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);
    fixture.detectChanges();

    expect(el.querySelector('.date')?.textContent?.trim()).toBe('Thứ Hai, 23/11/2026');
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Việc cần xử lý');
    const [first, second] = rows(el);
    expect(first).toContain('Hoàng Minh Đức');
    expect(first).toContain('Đang coaching');
    expect(first).toContain('Phase 2: Accumulation 2');
    expect(first).toContain('Tuần 2/4, 17–23/11');
    expect(first).toContain('Review tuần 2 chờ xem');
    expect(first).toContain('Nộp review tuần 2 07:30 hôm nay');
    expect(second).toContain('Chờ kích hoạt');
    expect(second).toContain('Tuần 4/4, kết thúc 29/11');
    expect(second).toContain('Thiếu check-in 1 ngày, sắp hết phase, chưa có phase kế tiếp');
    expect(second).toContain('Chưa có hoạt động');
    const actions = [...el.querySelectorAll('tbody a.action')] as HTMLAnchorElement[];
    expect(actions.map((a) => [a.textContent?.trim(), a.getAttribute('href'), a.classList.contains('primary')])).toEqual([
      ['Mở review', '/hoc-vien/a/review/p2/2', true],
      ['Xem hồ sơ', '/hoc-vien/b', false],
    ]);
    expect(el.querySelector('a.create')?.getAttribute('href')).toBe('/hoc-vien/moi');
    expect(TestBed.inject(DashboardGroupsStore).groups()).toEqual(DATA.groups);
  });

  // @BR-f08-dashboard-tien-do-011: chờ ngừng gõ 250ms rồi tìm
  it('searches with the typed keyword after typing pauses', () => {
    vi.useFakeTimers();
    const { http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);

    const input = el.querySelector('input[type=search]') as HTMLInputElement;
    input.value = 'duc';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(250);

    http.expectOne((r) => r.url === '/api/admin/dashboard' && r.params.get('q') === 'duc').flush({ ...DATA, rows: [DATA.rows[0]] });
  });

  // @BR-f08-dashboard-tien-do-012 @BR-f08-dashboard-tien-do-013
  it('reloads with the chosen status and phase filters', () => {
    const { http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);

    const [status, phase] = [...el.querySelectorAll('select')] as HTMLSelectElement[];
    expect([...status.options].map((o) => o.textContent?.trim())).toEqual(['Tất cả', 'Đang coaching', 'Chờ kích hoạt', 'Tạm dừng', 'Đã kết thúc']);
    expect([...phase.options].map((o) => o.textContent?.trim())).toEqual(['Tất cả', 'Đang chạy', 'Đã lên lịch', 'Nháp']);
    status.value = 'ended';
    status.dispatchEvent(new Event('change'));
    http.expectOne((r) => r.params.get('status') === 'ended').flush(DATA);
    phase.value = 'draft';
    phase.dispatchEvent(new Event('change'));
    http.expectOne((r) => r.params.get('status') === 'ended' && r.params.get('phase') === 'draft').flush(DATA);
  });

  // @BR-f08-dashboard-tien-do-014: nhóm chọn ở rail = ?nhom=
  it('asks for the group chosen in the URL and shows the empty-group sentence', async () => {
    TestBed.configureTestingModule({ providers: providers() });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/dashboard?nhom=review', DashboardComponent);
    TestBed.inject(HttpTestingController).expectOne((r) => r.params.get('group') === 'review').flush({ ...DATA, rows: [] });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('Không còn việc trong nhóm này. Chọn nhóm khác để xem tiếp.');
  });

  // @BR-f14-chinh-hanh-vi-nho-013: chưa có dữ liệu → đang tải, không câu rỗng
  it('says it is loading before data arrives', () => {
    const { el } = setup(); // tạo component, KHÔNG flush GET dashboard
    expect(el.querySelector('.table-wrap [aria-busy="true"]')?.textContent?.trim()).toBe('Đang tải việc cần xử lý…');
    expect(el.textContent).not.toContain('Không còn việc trong nhóm này');
  });

  // @BR-f14-chinh-hanh-vi-nho-016: tên học viên dẫn tới hồ sơ
  it('links the student name to the profile', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);
    fixture.detectChanges();
    expect(el.querySelector('a.name')?.getAttribute('href')).toBe('/hoc-vien/a');
  });

  it('says there are no student profiles when the coach has none and nothing is filtered', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush({ ...DATA, groups: DATA.groups.map((g) => ({ ...g, count: 0 })), rows: [] });
    fixture.detectChanges();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có hồ sơ học viên nào.');
  });

  // @BR-f14-chinh-hanh-vi-nho-014
  it('says nobody matches when a status filter is active and nothing matches', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);
    const [status] = [...el.querySelectorAll('select')] as HTMLSelectElement[];
    status.value = 'ended';
    status.dispatchEvent(new Event('change'));
    http.expectOne((r) => r.params.get('status') === 'ended').flush({ ...DATA, groups: DATA.groups.map((g) => ({ ...g, count: 0 })), rows: [] });
    fixture.detectChanges();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Không tìm thấy học viên phù hợp.');
  });

  // @BR-f14-chinh-hanh-vi-nho-014
  it('says nobody matches the search and shows an error when loading fails', () => {
    vi.useFakeTimers();
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);
    const input = el.querySelector('input[type=search]') as HTMLInputElement;
    input.value = 'xyz';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(250);
    http.expectOne((r) => r.params.get('q') === 'xyz').flush({ ...DATA, rows: [] });
    fixture.detectChanges();
    expect(el.textContent).toContain('Không tìm thấy học viên phù hợp.');

    input.value = 'trang';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(250);
    http.expectOne((r) => r.params.get('q') === 'trang').flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(el.textContent).toContain('Không tải được việc cần xử lý. Vui lòng tải lại trang.');
  });
});
