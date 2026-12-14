import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MyProgressApi } from './my-progress.api';

describe('MyProgressApi', () => {
  // @ADR-f13-tien-do-hoc-vien-001: một GET, không studentId
  it('gọi GET /api/client/me/progress', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: APP_CONFIG, useValue: { apiBaseUrl: '' } }, { provide: CLIENT_APP, useValue: 'client' }, provideHttpClient(), provideHttpClientTesting()],
    });
    const http = TestBed.inject(HttpTestingController);
    let done = false;
    TestBed.inject(MyProgressApi).get().subscribe(() => (done = true));
    const req = http.expectOne('/api/client/me/progress');
    expect(req.request.method).toBe('GET');
    req.flush({ today: '2026-11-23', programStart: null, phases: [], trend: { weeks: [], remarks: { weight: null, steps: null, sleep: null } }, milestones: [] });
    expect(done).toBe(true);
    http.verify();
  });
});
