import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { MyPlanApi } from './my-plan.api';

describe('MyPlanApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(MyPlanApi), http: TestBed.inject(HttpTestingController) };
  }

  // @ADR-f11-hom-nay-lich-dinh-duong-007: 4 endpoint /api/client/me/*, không gửi studentId (NFR-f11-hom-nay-lich-dinh-duong-001)
  it('calls the student endpoints', async () => {
    const { api, http } = setup();

    const today = firstValueFrom(api.today());
    http.expectOne({ method: 'GET', url: '/api/client/me/today' }).flush({ today: '2026-11-30' });
    expect((await today).today).toBe('2026-11-30');

    const week = firstValueFrom(api.week('p1', 2));
    http.expectOne({ method: 'GET', url: '/api/client/me/phases/p1/weeks/2' }).flush({ number: 2 });
    expect((await week).number).toBe(2);

    const nutrition = firstValueFrom(api.nutrition());
    http.expectOne({ method: 'GET', url: '/api/client/me/nutrition' }).flush({ phase: null });
    expect((await nutrition).phase).toBeNull();

    const move = firstValueFrom(api.move('p1', '2026-11-30', '2026-12-02'));
    const req = http.expectOne({ method: 'POST', url: '/api/client/me/phases/p1/session-moves' });
    expect(req.request.body).toEqual({ from: '2026-11-30', to: '2026-12-02' });
    req.flush(null, { status: 204, statusText: 'No Content' });
    await move;
    http.verify();
  });
});
