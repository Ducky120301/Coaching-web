import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { MyTrackingApi } from './my-tracking.api';

const SUMMARY = { status: 'Draft', progress: { logged: 4, total: 5 }, savedAt: '2026-11-23T14:47:00+00:00', exerciseVolume: 825 };

describe('MyTrackingApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(MyTrackingApi), http: TestBed.inject(HttpTestingController) };
  }

  // @ADR-f12-nhat-ky-checkin-009: 7 endpoint /api/client/me/* theo ngày, một request mỗi set, không gửi studentId
  it('calls the session-log endpoints', async () => {
    const { api, http } = setup();
    const base = '/api/client/me/session-logs/2026-11-23';

    const log = firstValueFrom(api.sessionLog('2026-11-23'));
    http.expectOne({ method: 'GET', url: base }).flush({ date: '2026-11-23' });
    expect((await log).date).toBe('2026-11-23');

    const save = firstValueFrom(api.saveSet('2026-11-23', 4, 2, { kg: 55, reps: 15 }));
    const put = http.expectOne({ method: 'PUT', url: `${base}/exercises/4/sets/2` });
    expect(put.request.body).toEqual({ kg: 55, reps: 15 });
    put.flush(SUMMARY);
    expect((await save).exerciseVolume).toBe(825);

    const del = firstValueFrom(api.deleteSet('2026-11-23', 4, 2));
    http.expectOne({ method: 'DELETE', url: `${base}/exercises/4/sets/2` }).flush(SUMMARY);
    expect((await del).progress.logged).toBe(4);

    const ex = firstValueFrom(api.saveExercise('2026-11-23', 4, { actualRir: '1', note: 'Đổi máy' }));
    const exReq = http.expectOne({ method: 'PUT', url: `${base}/exercises/4` });
    expect(exReq.request.body).toEqual({ actualRir: '1', note: 'Đổi máy' });
    exReq.flush(SUMMARY);
    await ex;

    const st = firstValueFrom(api.setStatus('2026-11-23', 'Completed'));
    const stReq = http.expectOne({ method: 'PUT', url: `${base}/status` });
    expect(stReq.request.body).toEqual({ status: 'Completed' });
    stReq.flush({ ...SUMMARY, status: 'Completed', exerciseVolume: null });
    expect((await st).status).toBe('Completed');

    http.verify();
  });

  // @ADR-f12-nhat-ky-checkin-009
  it('calls the check-in endpoints', async () => {
    const { api, http } = setup();
    const url = '/api/client/me/check-ins/2026-11-23';

    const get = firstValueFrom(api.checkIn('2026-11-23'));
    http.expectOne({ method: 'GET', url }).flush({ date: '2026-11-23' });
    expect((await get).date).toBe('2026-11-23');

    const body = { weightKg: 72.4, steps: 9000, sleepHours: 7.5, trainingAdherence: 9, dietAdherence: 8, waistCm: null, note: null };
    const save = firstValueFrom(api.saveCheckIn('2026-11-23', body));
    const put = http.expectOne({ method: 'PUT', url });
    expect(put.request.body).toEqual(body);
    put.flush({ date: '2026-11-23', savedAt: '2026-11-23T01:00:00+00:00' });
    expect((await save).savedAt).toBe('2026-11-23T01:00:00+00:00');

    http.verify();
  });

  // apiBaseUrl khác rỗng (staging: API ở host khác) → mọi URL đi qua AuthService.apiUrl
  it('prefixes every URL with the configured API base', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: 'https://api.example.test' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const api = TestBed.inject(MyTrackingApi);
    const http = TestBed.inject(HttpTestingController);
    void firstValueFrom(api.sessionLog('2026-11-23'));
    http.expectOne({ method: 'GET', url: 'https://api.example.test/api/client/me/session-logs/2026-11-23' }).flush({});
    void firstValueFrom(api.checkIn('2026-11-23'));
    http.expectOne({ method: 'GET', url: 'https://api.example.test/api/client/me/check-ins/2026-11-23' }).flush({});
    http.verify();
  });
});
