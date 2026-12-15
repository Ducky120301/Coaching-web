import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { DashboardGroupsStore } from './dashboard-groups.store';

describe('DashboardGroupsStore', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [{ provide: APP_CONFIG, useValue: { apiBaseUrl: '' } }, { provide: CLIENT_APP, useValue: 'admin' }, provideHttpClient(), provideHttpClientTesting()],
    });
    return { store: TestBed.inject(DashboardGroupsStore), http: TestBed.inject(HttpTestingController) };
  }

  // @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: số không lọc; BUG-01 mỗi lần gọi tải lại, lần mới huỷ lần đang chờ
  it('reloads unfiltered counts on each refresh, the latest load wins', () => {
    const { store, http } = setup();
    store.refresh();
    store.refresh();
    const reqs = http.match((r) => r.url === '/api/admin/dashboard');
    expect(reqs.length).toBe(2);
    expect(reqs[0].cancelled).toBe(true);
    expect(reqs[1].request.params.keys()).toEqual([]);
    reqs[1].flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    expect(store.groups()).toEqual([{ key: 'all', count: 2 }]);
    http.verify();
  });

  // @BR-f14-chinh-hanh-vi-nho-015: lỗi → giữ số đang có (lần đầu: không có số)
  it('keeps the current counts when loading fails', () => {
    const { store, http } = setup();
    store.refresh();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({}, { status: 500, statusText: 'Error' });
    expect(store.groups()).toBeNull();
    store.refresh();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    store.refresh();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({}, { status: 500, statusText: 'Error' });
    expect(store.groups()).toEqual([{ key: 'all', count: 2 }]);
    http.verify();
  });

  // @ADR-f14-chinh-hanh-vi-nho-009: dashboard ghi số của nó trong lúc rail đang tải → số của dashboard được giữ
  it('keeps the dashboard counts written while its own load was pending', () => {
    const { store, http } = setup();
    store.refresh();
    store.publish([{ key: 'all', count: 7 }]);
    const req = http.expectOne((r) => r.url === '/api/admin/dashboard');
    expect(req.cancelled).toBe(true);
    expect(store.groups()).toEqual([{ key: 'all', count: 7 }]);
  });
});
