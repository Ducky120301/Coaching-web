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

  // @ADR-f05c-nhan-ban-phase-009: tìm phase nguồn (từ khoá đã trim; trống = không gửi q) + nhân bản cho học viên đích
  it('searches source phases and clones one for the target student', () => {
    const { api, http } = setup();

    api.searchPhases('  ').subscribe();
    const all = http.expectOne((r) => r.method === 'GET' && r.url === '/api/admin/phases');
    expect(all.request.params.has('q')).toBe(false);
    all.flush([]);

    api.searchPhases('  nguyen ').subscribe();
    http.expectOne((r) => r.method === 'GET' && r.url === '/api/admin/phases' && r.params.get('q') === 'nguyen').flush([]);

    const body = { sourcePhaseId: 'p1', startDate: '2026-12-08' };
    api.clonePhase('s2', body).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/students/s2/phases/clone' }).request.body).toEqual(body);

    api.clonePhase('s2', { sourcePhaseId: 'p1', startDate: null }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/students/s2/phases/clone' }).request.body)
      .toEqual({ sourcePhaseId: 'p1', startDate: null });
    http.verify();
  });

  // @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-013: kiểm tra trước khi phát hành + phát hành
  it('reads the publish check and publishes a phase', () => {
    const { api, http } = setup();

    api.publishCheck('p1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1/publish-check' }).flush({});

    api.publishPhase('p1', { version: 'v1', startToday: true }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/publish' }).request.body).toEqual({ version: 'v1', startToday: true });
    http.verify();
  });

  // @ADR-f06a-phat-hanh-vong-doi-011: thu hồi + kết thúc
  it('unschedules and ends a phase', () => {
    const { api, http } = setup();

    api.unschedulePhase('p1', { version: 'v1' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/unschedule' }).request.body).toEqual({ version: 'v1' });

    api.endPhase('p2', { version: 'v2', nextStart: 'scheduled', reason: 'Học viên chấn thương vai', conclusion: 'Đạt cân nặng', nextPhaseNote: null }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v2', nextStart: 'scheduled', reason: 'Học viên chấn thương vai', conclusion: 'Đạt cân nặng', nextPhaseNote: null });
    http.verify();
  });

  // @ADR-f06b-phien-ban-giao-an-007: phiên bản — đọc bản chờ, tạo, sửa, huỷ
  it('reads, creates, edits and cancels a version', () => {
    const { api, http } = setup();
    api.listVersions('p1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1/versions' }).flush([]);
    const content = { name: 'Phase 2', startDate: '2026-11-10', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, sessions: [], version: 'v1' };
    const body = { version: 'v1', effectiveDate: '2026-11-24', reason: 'vai trái mỏi', content };

    api.getVersion('p1', 'v2').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1/versions/v2' });

    api.createVersion('p1', body).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/versions' }).request.body).toEqual(body);

    api.updateVersion('p1', 'v2', body).subscribe();
    expect(http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1/versions/v2' }).request.body).toEqual(body);

    api.cancelVersion('p1', 'v2', { version: 'v1' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/versions/v2/cancel' }).request.body).toEqual({ version: 'v1' });
  });

  // @ADR-f15-import-giao-an-claude-001: xem trước và tạo đều gửi lại file (+ quyết định) dạng multipart
  it('posts the Claude plan file and the decisions as multipart for preview and create', () => {
    const { api, http } = setup();
    const file = new File(['<html></html>'], 'giao-an.html', { type: 'text/html' });
    const decisions = { phases: [0], startDate: '2026-11-10', exercises: [], foods: [{ key: 'com trang', foodId: 'f1' }], confirmations: [] };

    api.previewImport('s1', file, null).subscribe();
    const first = http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phase-imports/preview' });
    expect((first.request.body as FormData).get('file')).toBeInstanceOf(File);
    expect(((first.request.body as FormData).get('file') as File).name).toBe('giao-an.html');
    expect((first.request.body as FormData).has('decisions')).toBe(false);

    api.previewImport('s1', file, decisions).subscribe();
    const second = http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phase-imports/preview' });
    expect(JSON.parse((second.request.body as FormData).get('decisions') as string)).toEqual(decisions);

    api.createImport('s1', file, decisions).subscribe();
    const created = http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phase-imports' });
    expect(JSON.parse((created.request.body as FormData).get('decisions') as string)).toEqual(decisions);
    http.verify();
  });
});
