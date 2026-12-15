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

  // @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: tải một lần, không lọc
  it('loads unfiltered counts once', () => {
    const { store, http } = setup();
    store.ensureLoaded();
    store.ensureLoaded();
    const req = http.expectOne((r) => r.url === '/api/admin/dashboard');
    expect(req.request.params.keys()).toEqual([]);
    req.flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    expect(store.groups()).toEqual([{ key: 'all', count: 2 }]);
    store.ensureLoaded();
    http.verify();
  });

  // @BR-f14-chinh-hanh-vi-nho-015: lỗi → không có số; lần gọi sau tải lại
  it('keeps no counts when loading fails and loads again on the next call', () => {
    const { store, http } = setup();
    store.ensureLoaded();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({}, { status: 500, statusText: 'Error' });
    expect(store.groups()).toBeNull();
    store.ensureLoaded();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    expect(store.groups()).toEqual([{ key: 'all', count: 2 }]);
    http.verify();
  });

  // @ADR-f14-chinh-hanh-vi-nho-009: dashboard ghi số của nó trong lúc rail đang tải → số của dashboard được giữ
  it('keeps the dashboard counts written while its own load was pending', () => {
    const { store, http } = setup();
    store.ensureLoaded();
    store.groups.set([{ key: 'all', count: 7 }]);
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    expect(store.groups()).toEqual([{ key: 'all', count: 7 }]);
  });
});
