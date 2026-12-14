import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { MyReview, MyWeekReport } from './my-review.models';
import { ReviewPageComponent } from './review-page.component';

const URL = '/api/client/me/reviews';

const REVIEW: MyReview = {
  phaseId: 'p2', phaseName: 'Phase 2', week: 2, weekCount: 4, from: '2026-11-17', to: '2026-11-23', deadline: '2026-11-23T23:59:59+07:00',
  status: 'NotSubmitted', late: false, latestNumber: 0, canEdit: true, blockedCode: null, report: null,
  form: { stress: null, note: null, photoUrl: null, videos: [] }, hasDraft: false,
  exercises: [{ exerciseId: 'e1', name: 'Incline dumbbell press' }, { exerciseId: 'e2', name: 'Lat pulldown' }],
  moreInfo: null, feedback: null,
};

/** Số liệu tuần 2 theo prototype HvReview. */
const metric = (metric: string, average: number | null, days: number, extra: object = {}) =>
  ({ metric, average, days, dayCount: 7, targetFrom: null, targetTo: null, targetText: null, previous: null, change: null, ...extra });
const REPORT: MyWeekReport = {
  schemaVersion: 1,
  sessions: { completed: 4, planned: 5, notCompleted: [{ date: '2026-11-22', name: 'Push 2', status: 'Draft' }] },
  metrics: [
    metric('Weight', 72.4, 7, { previous: 72.7, change: -0.3 }),
    metric('Steps', 10840, 6, { targetFrom: 10000, targetTo: 12000 }),
    metric('Sleep', 7.1, 6),
    metric('TrainingAdherence', 8.6, 7),
    metric('DietAdherence', 7.9, 7),
  ],
  stress: null, previousStress: null, hasPrevious: true, days: [],
  exercises: [
    { exerciseId: 'e1', name: 'Incline dumbbell press', volume: 1450, previousVolume: 1320, changePercent: 9.8 },
    { exerciseId: 'e3', name: 'Leg press', volume: null, previousVolume: null, changePercent: null },
  ],
};

describe('ReviewPageComponent (HV05)', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    // 10:00 ngày 23/11/2026 giờ Việt Nam — hạn review tuần 2 là hôm nay
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-11-23T03:00:00Z'));
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(), provideHttpClientTesting(),
        provideRouter([{ path: 'review/:phaseId/:tuan', component: ReviewPageComponent }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  async function open(review: MyReview = REVIEW) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/review/${review.phaseId}/${review.week}`);
    http.expectOne({ method: 'GET', url: `${URL}/${review.phaseId}/${review.week}` }).flush(review);
    harness.detectChanges();
    return { harness, el: harness.routeNativeElement as HTMLElement };
  }

  it('tiêu đề, hạn, chip Chưa nộp, nút "Nộp review tuần 2"', async () => {
    const { el } = await open();
    expect(el.querySelector('h1')!.textContent).toBe('Review tuần 2');
    expect(el.querySelector('.sub')!.textContent).toBe('17–23/11, hạn 23:59 hôm nay');
    expect(el.querySelector('.chip')!.textContent).toBe('Chưa nộp');
    expect(el.querySelector('button.submit')!.textContent).toBe('Nộp review tuần 2');
  });

  // @BR-f09-review-tuan-008 (web): nhãn Trễ
  it('hiện nhãn Trễ và chip Đã nộp', async () => {
    const { el } = await open({ ...REVIEW, status: 'Submitted', late: true, latestNumber: 1 });
    const chips = [...el.querySelectorAll('.chip')].map((c) => c.textContent);
    expect(chips).toEqual(['Đã nộp', 'Trễ']);
    expect(el.querySelector('button.submit')!.textContent).toBe('Nộp lại bản mới');
  });

  it('số liệu tuần theo định dạng prototype', async () => {
    const { el } = await open({ ...REVIEW, report: REPORT });
    const stats = [...el.querySelectorAll('.stat')].map((s) => [...s.children].map((c) => c.textContent));
    expect(stats).toEqual([
      ['Buổi hoàn thành', '4/5', 'Push 2 lưu dở'],
      ['Cân nặng TB', '72,4 kg', '−0,3 kg so với tuần 1, 7/7 ngày'],
      ['Bước TB', '10.840', 'Chỉ tiêu 10–12k, 6/7 ngày'],
      ['Ngủ TB', '7,1 giờ', '6/7 ngày'],
      ['Tuân thủ tập', '8,6/10', '7/7 ngày'],
      ['Tuân thủ ăn', '7,9/10', '7/7 ngày'],
    ]);
    const lifts = [...el.querySelectorAll('.lifts li')].map((l) => l.textContent);
    expect(lifts).toEqual(['Incline dumbbell press1.450 kg, +9,8%']);
  });

  // @BR-f09-review-tuan-010 (web): nộp với stress đã chọn, basedOn = latestNumber
  it('nộp gửi basedOn + stress + link, chặn bấm hai lần', async () => {
    const { harness, el } = await open();
    el.querySelectorAll<HTMLButtonElement>('[role="radio"]')[3].click();
    const photo = el.querySelector<HTMLInputElement>('#dr')!;
    photo.value = ' https://drive.google.com/drive/folders/1aX ';
    photo.dispatchEvent(new Event('input'));
    harness.detectChanges();
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    const req = http.expectOne({ method: 'POST', url: `${URL}/p2/2/submissions` });
    expect(req.request.body).toEqual({ basedOn: 0, stress: 4, note: null, photoUrl: 'https://drive.google.com/drive/folders/1aX', videos: [] });
    req.flush({ ...REVIEW, status: 'Submitted', latestNumber: 1, form: { ...REVIEW.form, stress: 4 } });
    harness.detectChanges();
    expect(el.textContent).toContain('Đã nộp review tuần 2. Coach sẽ phản hồi trên trang Tiến độ.');
    expect(el.querySelector('button.submit')!.textContent).toBe('Nộp lại bản mới');
    expect(el.querySelector('.chip')!.textContent).toBe('Đã nộp');
  });

  // @BR-f09-review-tuan-023 (web): bản cũ → 409 review.stale, câu lỗi lấy từ ProblemDetails.title
  it('hiện câu lỗi của API (title)', async () => {
    const { harness, el } = await open({ ...REVIEW, status: 'Submitted', latestNumber: 1, form: { ...REVIEW.form, stress: 5 } });
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    http.expectOne(`${URL}/p2/2/submissions`).flush(
      { title: 'Review đã có bản mới, hãy tải lại.', type: 'review.stale', code: 'review.stale', status: 409 }, { status: 409, statusText: 'Conflict' });
    // NFR-f09-review-tuan-004 (web): tự tải lại review — lần nộp sau dựa trên bản mới nhất, câu lỗi và stress đang chọn giữ nguyên
    http.expectOne({ method: 'GET', url: `${URL}/p2/2` }).flush({ ...REVIEW, status: 'Submitted', latestNumber: 2, form: { ...REVIEW.form, stress: 3 } });
    harness.detectChanges();
    expect(el.querySelector('[role="alert"]')!.textContent).toBe('Review đã có bản mới, hãy tải lại.');
    expect(el.querySelector<HTMLButtonElement>('button.submit')!.disabled).toBe(false);
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    const again = http.expectOne({ method: 'POST', url: `${URL}/p2/2/submissions` });
    expect(again.request.body).toEqual(expect.objectContaining({ basedOn: 2, stress: 5 }));
    again.flush({ ...REVIEW, status: 'Submitted', latestNumber: 3, form: { ...REVIEW.form, stress: 5 } });
  });

  // @BR-f09-review-tuan-012 (web): lỗi link hiện dưới khu "Ảnh và video", không ở khối hành động
  it('lỗi theo trường hiện dưới trường liên quan', async () => {
    const { harness, el } = await open({ ...REVIEW, form: { ...REVIEW.form, stress: 4, photoUrl: 'https://facebook.com/abc' } });
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    http.expectOne(`${URL}/p2/2/submissions`).flush(
      { title: 'Chỉ nhận link Google Drive.', type: 'review.link_invalid', code: 'review.link_invalid', status: 400 }, { status: 400, statusText: 'Bad Request' });
    harness.detectChanges();
    const alerts = el.querySelectorAll('[role="alert"]');
    expect(alerts.length).toBe(1);
    expect(alerts[0].textContent).toBe('Chỉ nhận link Google Drive.');
    expect(alerts[0].closest('section')!.getAttribute('aria-labelledby')).toBe('h-dk');
  });

  // @BR-f09-review-tuan-016 (web): lưu nháp không cần stress, gửi video theo bài
  it('lưu nháp gửi video đã thêm', async () => {
    const { harness, el } = await open();
    el.querySelector<HTMLButtonElement>('button.dashed')!.click();
    harness.detectChanges();
    const select = el.querySelector<HTMLSelectElement>('#vb')!;
    select.value = 'e2';
    select.dispatchEvent(new Event('change'));
    const link = el.querySelector<HTMLInputElement>('#vl')!;
    link.value = 'https://drive.google.com/file/d/7Qp/view';
    link.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button.add')!.click();
    harness.detectChanges();
    expect(el.querySelector('.video .vt')!.textContent).toBe('Video form: Lat pulldown');
    el.querySelector<HTMLButtonElement>('button.draft')!.click();
    const req = http.expectOne({ method: 'PUT', url: `${URL}/p2/2/draft` });
    expect(req.request.body).toEqual({ stress: null, note: null, photoUrl: null, videos: [{ exerciseId: 'e2', url: 'https://drive.google.com/file/d/7Qp/view' }] });
    req.flush({ ...REVIEW, status: 'Draft', hasDraft: true,
      form: { ...REVIEW.form, videos: [{ exerciseId: 'e2', name: 'Lat pulldown', url: 'https://drive.google.com/file/d/7Qp/view' }] } });
    harness.detectChanges();
    expect(el.querySelector('[role="status"]')!.textContent).toBe('Đã lưu nháp lúc 10:00.');
    expect(el.querySelector('.chip')!.textContent).toBe('Nháp');
  });

  // @BR-f09-review-tuan-011 @BR-f09-review-tuan-013 (web): giới hạn độ dài ô nhập
  it('giới hạn độ dài ghi chú và link', async () => {
    const { el } = await open();
    expect(el.querySelector('#gc')!.getAttribute('maxlength')).toBe('2000');
    expect(el.querySelector('#dr')!.getAttribute('maxlength')).toBe('2048');
  });

  // @BR-f09-review-tuan-027 (web): Cần bổ sung hiện các mục
  it('hiện mục cần bổ sung', async () => {
    const { el } = await open({ ...REVIEW, status: 'NeedsMoreInfo', latestNumber: 1,
      moreInfo: { items: ['Cấp quyền xem video form'], at: '2026-11-23T14:00:00Z' } });
    expect(el.querySelector('.ask')!.textContent).toContain('Cấp quyền xem video form');
    expect(el.querySelector('.chip')!.textContent).toBe('Cần bổ sung');
  });

  // @BR-f09-review-tuan-020 (web): chỉ xem khi server không cho sửa
  it('khoá form và hiện lý do khi không sửa được', async () => {
    const { el } = await open({ ...REVIEW, status: 'Responded', latestNumber: 1, canEdit: false, blockedCode: 'review.already_responded',
      feedback: { weekComment: 'Tuần tốt.', exercises: [{ name: 'Lat pulldown', comment: 'Giữ nhịp.' }], at: '2026-11-24T02:00:00Z' } });
    expect(el.querySelector('button.submit')).toBeNull();
    expect(el.querySelector<HTMLTextAreaElement>('#gc')!.disabled).toBe(true);
    expect(el.textContent).toContain('Review đã được coach phản hồi.');
    expect(el.querySelector('.fb')!.textContent).toContain('Tuần tốt.');
    expect(el.querySelector('.fb-date')!.textContent).toBe('24/11');
  });

  it('bỏ phản hồi muộn của tuần cũ khi đổi tuần', async () => {
    const { harness, el } = await open();
    const nav = harness.navigateByUrl('/review/p2/3');
    await nav;
    const week3 = http.expectOne(`${URL}/p2/3`);
    week3.flush({ ...REVIEW, week: 3, from: '2026-11-24', to: '2026-11-30' });
    harness.detectChanges();
    expect(el.querySelector('h1')!.textContent).toBe('Review tuần 3');

    // nộp tuần 3 rồi đổi sang tuần 2 trước khi có phản hồi → không ghi đè tuần 2
    el.querySelectorAll<HTMLButtonElement>('[role="radio"]')[0].click();
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    const submit = http.expectOne(`${URL}/p2/3/submissions`);
    await harness.navigateByUrl('/review/p2/2');
    const week2 = http.expectOne(`${URL}/p2/2`);
    expect(submit.cancelled).toBe(false);
    week2.flush(REVIEW);
    submit.flush({ ...REVIEW, week: 3, status: 'Submitted', latestNumber: 1 });
    harness.detectChanges();
    expect(el.querySelector('h1')!.textContent).toBe('Review tuần 2');
    expect(el.querySelector('.chip')!.textContent).toBe('Chưa nộp');
    expect(el.querySelector('[role="status"]')).toBeNull();
  });

  it('huỷ lần tải tuần cũ khi đổi tuần', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/review/p2/2');
    const old = http.expectOne(`${URL}/p2/2`);
    await harness.navigateByUrl('/review/p2/3');
    expect(old.cancelled).toBe(true);
    http.expectOne(`${URL}/p2/3`).flush({ ...REVIEW, week: 3 });
    harness.detectChanges();
    expect((harness.routeNativeElement as HTMLElement).querySelector('h1')!.textContent).toBe('Review tuần 3');
  });
});
