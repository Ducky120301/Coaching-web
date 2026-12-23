import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, Routes, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { DashboardGroupsStore } from '../dashboard/dashboard-groups.store';
import { AdminShellComponent } from './admin-shell.component';

@Component({ template: '' })
class BlankPage {}

/** Rail gom các lần kích hoạt tải số đếm trong ~150ms (debounce) — chờ qua cửa sổ đó. */
const settle = () => new Promise((r) => setTimeout(r, 200));

describe('AdminShellComponent', () => {
  function setup(routes: Routes = []) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(AdminShellComponent);
    fixture.detectChanges();
    return { fixture, http: TestBed.inject(HttpTestingController), el: fixture.nativeElement as HTMLElement };
  }

  it('shows the coach name from /api/admin/profile in the rail user menu', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/profile').flush({ id: '1', displayName: 'Coach Duobexiuuu', email: 'c@x.vn' });
    fixture.detectChanges();

    expect(el.querySelector('aside.rail dbx-user-menu')?.textContent).toContain('Coach Duobexiuuu');
    expect(el.querySelector('nav a')?.textContent?.trim()).toBe('Dashboard');
  });

  it('keeps the rail usable when the profile cannot be loaded', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/profile').flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(el.querySelector('aside.rail dbx-user-menu')).not.toBeNull();
  });

  it('lists the libraries in the rail after the student items, foods right under exercises', () => {
    const { el } = setup();

    const links = [...el.querySelectorAll('nav[aria-label="Admin"] > a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')]);
    expect(links).toEqual([
      ['Dashboard', '/dashboard'],
      ['Tạo hồ sơ học viên', '/hoc-vien/moi'],
      ['Thư viện bài tập', '/thu-vien/bai-tap'],
      ['Thư viện thực phẩm', '/thu-vien/thuc-pham'],
    ]);
  });

  it('marks only the food library current on the food list and the add form', async () => {
    const { fixture, el } = setup([
      { path: 'thu-vien/thuc-pham', component: BlankPage },
      { path: 'thu-vien/thuc-pham/moi', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);
    const current = () => [...el.querySelectorAll('nav[aria-label="Admin"] a[aria-current="page"]')].map((a) => a.textContent?.trim());

    await router.navigateByUrl('/thu-vien/thuc-pham');
    await fixture.whenStable();
    expect(current()).toEqual(['Thư viện thực phẩm']);

    await router.navigateByUrl('/thu-vien/thuc-pham/moi');
    await fixture.whenStable();
    expect(current()).toEqual(['Thư viện thực phẩm']);
  });

  it('keeps the library rail item current when navigating inside the app from the list to the add form', async () => {
    const { fixture, el } = setup([
      { path: 'thu-vien/bai-tap', component: BlankPage },
      { path: 'thu-vien/bai-tap/moi', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);
    const current = () => [...el.querySelectorAll('nav[aria-label="Admin"] a[aria-current="page"]')].map((a) => a.textContent?.trim());

    await router.navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    expect(current()).toEqual(['Thư viện bài tập']);

    await router.navigateByUrl('/thu-vien/bai-tap/moi');
    await fixture.whenStable();
    expect(current()).toEqual(['Thư viện bài tập']);
  });

  // @ADR-f09-review-tuan-012: khối có thêm "Review tuần" giữa Hồ sơ và Giáo án (thứ tự prototype Admin-Review)
  it('shows the viewed student block with Hồ sơ, Review tuần and Giáo án on student routes only', async () => {
    const { fixture, http, el } = setup([
      { path: 'dashboard', component: BlankPage },
      { path: 'hoc-vien/moi', component: BlankPage },
      { path: 'hoc-vien/:id', component: BlankPage },
      { path: 'hoc-vien/:id/giao-an', component: BlankPage },
      { path: 'hoc-vien/:id/giao-an/:phaseId', component: BlankPage },
      { path: 'hoc-vien/:id/review/:phaseId/:tuan', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);
    const block = () => el.querySelector('nav[aria-label="Admin"] .viewing');
    const current = () => [...el.querySelectorAll('.viewing a[aria-current="page"]')].map((a) => a.textContent?.trim());

    await router.navigateByUrl('/hoc-vien/s1/giao-an');
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(block()?.querySelector('.cap')?.textContent?.trim()).toBe('Đang xem học viên');
    expect(block()?.querySelector('.name')?.textContent?.trim()).toBe('Phạm Hoàng Quân');
    expect(block()?.querySelector('.ava')?.textContent?.trim()).toBe('PQ');
    expect([...block()!.querySelectorAll('a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Hồ sơ', '/hoc-vien/s1'],
      ['Review tuần', '/hoc-vien/s1/review'],
      ['Giáo án', '/hoc-vien/s1/giao-an'],
    ]);
    expect(current()).toEqual(['Giáo án']);

    await router.navigateByUrl('/hoc-vien/s1/giao-an/p1');
    await fixture.whenStable();
    expect(current()).toEqual(['Giáo án']);

    await router.navigateByUrl('/hoc-vien/s1');
    await fixture.whenStable();
    http.expectNone('/api/admin/students/s1'); // cùng học viên → không tải lại tên
    expect(current()).toEqual(['Hồ sơ']);

    await router.navigateByUrl('/hoc-vien/s1/review/p2/2');
    await fixture.whenStable();
    expect(current()).toEqual(['Review tuần']);

    await router.navigateByUrl('/hoc-vien/moi');
    await fixture.whenStable();
    expect(block()).toBeNull();

    await router.navigateByUrl('/dashboard');
    await fixture.whenStable();
    expect(block()).toBeNull();
  });

  // @ADR-f10-chuyen-phase-006: mục "Tổng kết và chuyển phase" trỏ tới phase sống; chỉ mục đang mở mang aria-current
  it('adds Tổng kết và chuyển phase for the live phase of the viewed student', async () => {
    const { fixture, http, el } = setup([
      { path: 'hoc-vien/:id/giao-an', component: BlankPage },
      { path: 'hoc-vien/:id/giao-an/:phaseId/tong-ket', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/hoc-vien/s1/giao-an/p2/tong-ket');
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân' });
    http.expectOne('/api/admin/students/s1/phases').flush([
      { id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended' },
      { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Paused' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    const links = [...el.querySelectorAll('.viewing a')];
    expect(links.map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Hồ sơ', '/hoc-vien/s1'],
      ['Review tuần', '/hoc-vien/s1/review'],
      ['Giáo án', '/hoc-vien/s1/giao-an'],
      ['Tổng kết và chuyển phase', '/hoc-vien/s1/giao-an/p2/tong-ket'],
    ]);
    expect(links.filter((a) => a.getAttribute('aria-current') === 'page').map((a) => a.textContent?.trim())).toEqual(['Tổng kết và chuyển phase']);
  });

  // @ADR-f10-chuyen-phase-006: trên màn tổng kết của phase đã kết thúc, mục trỏ phase sống không mang aria-current; vào màn tổng kết khác thì nạp lại phase sống
  it('marks the summary item only for its own phase and reloads the live phase on a summary route', async () => {
    const { fixture, http, el } = setup([{ path: 'hoc-vien/:id/giao-an/:phaseId/tong-ket', component: BlankPage }]);
    const router = TestBed.inject(Router);
    const links = () => [...el.querySelectorAll('.viewing a')];
    const current = () => links().filter((a) => a.getAttribute('aria-current') === 'page').map((a) => a.textContent?.trim());

    await router.navigateByUrl('/hoc-vien/s1/giao-an/p1/tong-ket');
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân' });
    http.expectOne('/api/admin/students/s1/phases').flush([
      { id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended' },
      { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(links().map((a) => a.getAttribute('href'))).toContain('/hoc-vien/s1/giao-an/p2/tong-ket');
    expect(current()).toEqual([]);

    await router.navigateByUrl('/hoc-vien/s1/giao-an/p2/tong-ket');
    http.expectOne('/api/admin/students/s1/phases').flush([
      { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Ended' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(links().map((a) => a.textContent?.trim())).toEqual(['Hồ sơ', 'Review tuần', 'Giáo án']);
  });

  // @BR-f14-chinh-hanh-vi-nho-015: trang khác dashboard → rail tự tải và luôn có 7 nhóm
  it('shows the task groups on other pages without opening the dashboard', async () => {
    const { fixture, el } = setup([{ path: 'thu-vien/bai-tap', component: BlankPage }]);
    await TestBed.inject(Router).navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelectorAll('.subnav a.sub').length).toBe(7);
    await settle();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/admin/dashboard').flush({
      today: '2026-11-23', groups: [{ key: 'all', count: 4 }, { key: 'review', count: 2 }], rows: [],
    });
    fixture.detectChanges();
    expect(el.querySelector('.subnav a.sub .cnt')?.textContent?.trim()).toBe('4');
  });

  // @BR-f14-chinh-hanh-vi-nho-015 ví dụ 3: tải số đếm lỗi → vẫn đủ 7 nhóm, không kèm số
  it('still shows the seven task groups without counts when the counts fail to load', async () => {
    const { fixture, el } = setup([{ path: 'thu-vien/bai-tap', component: BlankPage }]);
    await TestBed.inject(Router).navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    await settle();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/admin/dashboard').flush({}, { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    expect(el.querySelectorAll('.subnav a.sub').length).toBe(7);
    expect(el.querySelectorAll('.subnav .cnt').length).toBe(0);
  });

  // @BR-f08-dashboard-tien-do-014 @BR-f08-dashboard-tien-do-015: mục con dưới Dashboard theo prototype — nhãn, số đếm, link ?nhom=, mục đang chọn
  it('shows the task groups with their counts under Dashboard once the dashboard has loaded', async () => {
    const { fixture, el } = setup([{ path: 'dashboard', component: BlankPage }]);
    TestBed.inject(DashboardGroupsStore).groups.set([
      { key: 'all', count: 10 }, { key: 'review', count: 3 }, { key: 'overdue', count: 1 }, { key: 'missing', count: 2 },
      { key: 'ending', count: 2 }, { key: 'noNext', count: 1 }, { key: 'pending', count: 2 },
    ]);
    await TestBed.inject(Router).navigateByUrl('/dashboard?nhom=review');
    await fixture.whenStable();
    fixture.detectChanges();

    const subs = [...el.querySelectorAll('.subnav a.sub')];
    expect(subs.map((a) => [a.childNodes[0].textContent?.trim(), a.querySelector('.cnt')?.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Tất cả', '10', '/dashboard'],
      ['Review chờ xem', '3', '/dashboard?nhom=review'],
      ['Phase quá hạn', '1', '/dashboard?nhom=overdue'],
      ['Thiếu log, check-in', '2', '/dashboard?nhom=missing'],
      ['Sắp hết phase', '2', '/dashboard?nhom=ending'],
      ['Chưa có phase sau', '1', '/dashboard?nhom=noNext'],
      ['Chờ kích hoạt', '2', '/dashboard?nhom=pending'],
    ]);
    expect(el.querySelector('.subnav a.sub[aria-current="page"]')?.childNodes[0].textContent?.trim()).toBe('Review chờ xem');
    expect(el.querySelector('.subnav .cnt.hot')?.textContent?.trim()).toBe('3');
  });
  // BUG-01 @BR-f14-chinh-hanh-vi-nho-015: số đếm trên rail làm mới khi điều hướng sang trang khác và sau mỗi thay đổi dữ liệu — không cần F5
  it('reloads the task group counts after each navigation outside the dashboard and after a data change', async () => {
    const { fixture, el } = setup([{ path: 'thu-vien/bai-tap', component: BlankPage }, { path: 'hoc-vien/moi', component: BlankPage }]);
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    await settle();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });

    await router.navigateByUrl('/hoc-vien/moi');
    await fixture.whenStable();
    await settle();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 3 }], rows: [] });
    fixture.detectChanges();
    expect(el.querySelector('.subnav a.sub .cnt')?.textContent?.trim()).toBe('3');

    TestBed.inject(DashboardGroupsStore).invalidate();
    await settle();
    const req = http.expectOne((r) => r.url === '/api/admin/dashboard');
    expect(req.request.params.keys()).toEqual([]);
    req.flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    fixture.detectChanges();
    expect(el.querySelector('.subnav a.sub .cnt')?.textContent?.trim()).toBe('2');
  });

  // @ADR-f14-chinh-hanh-vi-nho-009: trên /dashboard số do dashboard đặt (sau tìm / lọc) — rail không tự tải đè
  it('does not reload the counts itself on the dashboard', async () => {
    const { fixture } = setup([{ path: 'dashboard', component: BlankPage }]);
    await TestBed.inject(Router).navigateByUrl('/dashboard');
    await fixture.whenStable();
    TestBed.inject(DashboardGroupsStore).invalidate();
    await settle();
    TestBed.inject(HttpTestingController).expectNone((r) => r.url === '/api/admin/dashboard');
  });

  // BUG-01 (review): lệnh ghi xong rồi điều hướng ngay (vd. tạo học viên → mở hồ sơ) chỉ tải số đếm một lần
  it('loads the counts once for a data change followed right away by a navigation', async () => {
    const { fixture } = setup([{ path: 'thu-vien/bai-tap', component: BlankPage }, { path: 'hoc-vien/moi', component: BlankPage }]);
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    await settle();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });

    TestBed.inject(DashboardGroupsStore).invalidate();
    await router.navigateByUrl('/hoc-vien/moi');
    await fixture.whenStable();
    await settle();
    expect(http.match((r) => r.url === '/api/admin/dashboard').length).toBe(1);
  });

  // BUG-01 (review): chỉ đổi query (vd. ?bai= trong thư viện) không phải sang trang khác → không tải lại số đếm
  it('does not reload the counts when only the query params change', async () => {
    const { fixture } = setup([{ path: 'thu-vien/bai-tap', component: BlankPage }]);
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    await settle();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });

    await router.navigateByUrl('/thu-vien/bai-tap?bai=e1');
    await fixture.whenStable();
    await settle();
    http.expectNone((r) => r.url === '/api/admin/dashboard');
  });

  // Yêu cầu PO 2026-12-23: trang dài thì chỉ nội dung cuộn — rail đứng yên (nút Đăng xuất luôn thấy), rail quá cao thì tự cuộn riêng
  it('keeps the rail fixed in the viewport while the page scrolls', () => {
    const { el } = setup();
    const rail = getComputedStyle(el.querySelector('aside.rail')!);
    expect(rail.position).toBe('sticky');
    expect(rail.top).toBe('0px');
    expect(rail.height).toBe(`${window.innerHeight}px`); // 100vh
    expect(rail.overflowY).toBe('hidden');
    // menu dài hơn màn hình thì chỉ menu cuộn — khối người dùng (Đăng xuất) luôn ghim ở đáy rail
    const nav = getComputedStyle(el.querySelector('aside.rail nav')!);
    expect(nav.overflowY).toBe('auto');
    expect(nav.minHeight).toBe('0px');
    expect(nav.flexShrink).toBe('1'); // co lại khi thiếu chỗ, không giãn (giữ vị trí nút Check-in như prototype)
    expect(rail.alignSelf).toBe('flex-start');
  });
});
