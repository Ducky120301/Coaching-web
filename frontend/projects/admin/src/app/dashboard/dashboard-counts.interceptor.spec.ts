import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';
import { DashboardGroupsStore } from './dashboard-groups.store';
import { dashboardCountsInterceptor } from './dashboard-counts.interceptor';

// BUG-01 @BR-f14-chinh-hanh-vi-nho-015: thay đổi dữ liệu thành công ở /api/admin (tạo học viên, kết thúc coaching, mở review…) → số đếm nhóm việc cũ
describe('dashboardCountsInterceptor', () => {
  function setup() {
    const invalidate = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        { provide: DashboardGroupsStore, useValue: { invalidate } },
        provideHttpClient(withInterceptors([dashboardCountsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    return { invalidate, http: TestBed.inject(HttpClient), ctrl: TestBed.inject(HttpTestingController) };
  }

  it('marks the counts stale after a successful admin change', () => {
    const { invalidate, http, ctrl } = setup();
    http.post('/api/admin/students/s1/reviews/p1/1/viewed', { number: 1 }).subscribe();
    expect(invalidate).not.toHaveBeenCalled();
    ctrl.expectOne('/api/admin/students/s1/reviews/p1/1/viewed').flush({});
    expect(invalidate).toHaveBeenCalledTimes(1);
  });

  it('ignores reads, failed changes and non-admin calls', () => {
    const { invalidate, http, ctrl } = setup();
    http.get('/api/admin/students').subscribe();
    http.post('/api/admin/students', {}).subscribe({ error: () => undefined });
    http.post('/api/auth/refresh', {}).subscribe();
    ctrl.expectOne((r) => r.method === 'GET' && r.url === '/api/admin/students').flush([]);
    ctrl.expectOne((r) => r.method === 'POST' && r.url === '/api/admin/students').flush({}, { status: 409, statusText: 'Conflict' });
    ctrl.expectOne('/api/auth/refresh').flush({});
    expect(invalidate).not.toHaveBeenCalled();
  });
});
