import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PlansApi } from './plans.api';

describe('PlansApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(PlansApi), http: TestBed.inject(HttpTestingController) };
  }

  it('calls the contract routes', () => {
    const { api, http } = setup();
    const info = { name: 'PPL', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null };

    api.listPhases('s1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/students/s1/phases' }).flush([]);

    api.createPhase('s1', info).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phases' }).request.body).toEqual(info);

    api.getPhase('p1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' });

    const body = { ...info, sessions: [], version: 'v1' };
    api.savePhase('p1', body).subscribe();
    expect(http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' }).request.body).toEqual(body);

    api.deletePhase('p1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/admin/phases/p1' });

    api.exerciseDefaults('x1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phase-exercise-defaults/x1' });
    http.verify();
  });

  it('sends the F05b parts of the phase body unchanged', () => {
    const { api, http } = setup();
    const body = {
      name: 'PPL', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, sessions: [], version: 'v1',
      meals: [{ id: null, originalMealId: null, name: 'Bữa trưa', startTime: '12:00', endTime: '13:00',
        items: [{ id: null, originalItemId: null, foodId: 'f-uc', quantity: 200 }] }],
      pinOriginalMenu: true,
      supplements: [{ name: 'Creatine', dose: '5 gram', group: 'PreWorkout' as const, timing: null }],
    };

    api.savePhase('p1', body).subscribe();

    expect(http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' }).request.body).toEqual(body);
    http.verify();
  });
});
