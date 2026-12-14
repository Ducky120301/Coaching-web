import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { afterEach, describe, expect, it } from 'vitest';
import { MyReviewApi } from './my-review.api';
import { statusChip } from './my-review.models';

const BASE = '/api/client/me/reviews';
const BODY = { stress: 4, note: 'Vai trái hơi mỏi', photoUrl: 'https://drive.google.com/drive/folders/1aX', videos: [{ exerciseId: 'e1', url: 'https://drive.google.com/file/d/7Qp/view' }] };

describe('MyReviewApi', () => {
  let http: HttpTestingController;

  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(MyReviewApi);
  }
  afterEach(() => http.verify());

  // @ADR-f09-review-tuan-008: /api/client/me/reviews, không gửi studentId (NFR-f09-review-tuan-001)
  it('list() GET danh sách review', async () => {
    const api = setup();
    const res = firstValueFrom(api.list());
    http.expectOne({ method: 'GET', url: BASE }).flush({ weeks: [], feedback: [] });
    expect((await res).weeks).toEqual([]);
  });

  it('get() GET một tuần', async () => {
    const api = setup();
    const res = firstValueFrom(api.get('p2', 2));
    http.expectOne({ method: 'GET', url: `${BASE}/p2/2` }).flush({ week: 2 });
    expect((await res).week).toBe(2);
  });

  it('saveDraft() PUT …/draft với nội dung form', async () => {
    const api = setup();
    const res = firstValueFrom(api.saveDraft('p2', 2, BODY));
    const req = http.expectOne({ method: 'PUT', url: `${BASE}/p2/2/draft` });
    expect(req.request.body).toEqual(BODY);
    req.flush({ status: 'Draft' });
    expect((await res).status).toBe('Draft');
  });

  it('submit() POST …/submissions với basedOn', async () => {
    const api = setup();
    const res = firstValueFrom(api.submit('p2', 2, { ...BODY, basedOn: 1 }));
    const req = http.expectOne({ method: 'POST', url: `${BASE}/p2/2/submissions` });
    expect(req.request.body).toEqual({ ...BODY, basedOn: 1 });
    req.flush({ status: 'Submitted', latestNumber: 2 });
    expect((await res).latestNumber).toBe(2);
  });
});

describe('statusChip', () => {
  it('chữ và tông theo trạng thái', () => {
    expect(statusChip('NotSubmitted')).toEqual({ text: 'Chưa nộp', tone: 'soft' });
    expect(statusChip('Draft')).toEqual({ text: 'Nháp', tone: 'soft' });
    expect(statusChip('Submitted')).toEqual({ text: 'Đã nộp', tone: 'ok' });
    expect(statusChip('Viewed')).toEqual({ text: 'Coach đã xem', tone: 'ok' });
    expect(statusChip('NeedsMoreInfo')).toEqual({ text: 'Cần bổ sung', tone: 'warn' });
    expect(statusChip('Responded')).toEqual({ text: 'Đã phản hồi', tone: 'ok' });
  });
});

