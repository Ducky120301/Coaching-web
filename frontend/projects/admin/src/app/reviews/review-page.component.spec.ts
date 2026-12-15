import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ReviewEntryComponent } from './review-entry.component';
import { ReviewPageComponent } from './review-page.component';
import { AdminReview, AdminReviewWeek } from './review.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const BASE = '/api/admin/students/s1/reviews';

const REVIEW: AdminReview = {
  student: { id: 's1', fullName: 'Hoàng Minh Đức' }, phaseId: 'p2', phaseNumber: 2, phaseName: 'Accumulation 2', week: 2, weekCount: 4,
  from: '2026-11-17', to: '2026-11-23', deadline: '2026-11-23T23:59:59+07:00', late: false, status: 'Submitted', latestNumber: 1, number: 1,
  submittedAt: '2026-11-23T00:30:00Z', versions: [{ number: 1, submittedAt: '2026-11-23T00:30:00Z' }], stress: 4,
  note: 'Push 2 chủ nhật hết giờ nên còn 2 bài.', links: [{ key: 'photo', label: 'Ảnh bốn góc tuần 2 (Drive)', url: 'https://drive.google.com/x', mark: 'Ok' }],
  report: {
    schemaVersion: 1, sessions: { completed: 4, planned: 5, notCompleted: [{ date: '2026-11-22', name: 'Push 2', status: 'Draft' }] },
    metrics: [{ metric: 'Steps', average: 10840, days: 6, dayCount: 7, targetFrom: 10000, targetTo: 12000, targetText: null, previous: 9620, change: 1220 }],
    stress: 4, previousStress: 5, hasPrevious: true,
    days: [{ date: '2026-11-22', session: { name: 'Push 2', status: 'Draft', logged: 3, total: 5 }, weightKg: 72.2, steps: 10900, sleepHours: 7, trainingAdherence: 8, dietAdherence: null }],
    exercises: [{ exerciseId: 'e1', name: 'Incline dumbbell press', previousSets: [{ kg: 24, reps: 10 }], sets: [{ kg: 26, reps: 9 }], previousVolume: 648, volume: 650, changePercent: 0.3 }],
  },
  exercises: [{ exerciseId: 'e1', name: 'Machine shoulder press' }], response: null, moreInfo: null,
  suggestions: ['Thêm check-in thứ Sáu 20/11'], planUpdateFrom: '2026-11-24',
};

const WEEKS: AdminReviewWeek[] = [
  { phaseId: 'p2', phaseName: 'Phase 2', week: 1, weekCount: 4, from: '2026-11-10', to: '2026-11-16', status: 'Responded', late: false, latestNumber: 1, submittedAt: '2026-11-16T01:00:00Z' },
  { phaseId: 'p2', phaseName: 'Phase 2', week: 2, weekCount: 4, from: '2026-11-17', to: '2026-11-23', status: 'Submitted', late: false, latestNumber: 1, submittedAt: '2026-11-23T00:30:00Z' },
  { phaseId: 'p2', phaseName: 'Phase 2', week: 3, weekCount: 4, from: '2026-11-24', to: '2026-11-30', status: 'NotSubmitted', late: false, latestNumber: 0, submittedAt: null },
];

function configure() {
  TestBed.configureTestingModule({
    providers: [
      { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
      { provide: CLIENT_APP, useValue: 'admin' },
      provideRouter([]),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  return TestBed.inject(HttpTestingController);
}

describe('ReviewPageComponent (AD06)', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  async function open(review: AdminReview = REVIEW, ban?: string) {
    const http = configure();
    const fixture = TestBed.createComponent(ReviewPageComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p2');
    fixture.componentRef.setInput('tuan', '2');
    if (ban) fixture.componentRef.setInput('ban', ban);
    fixture.detectChanges();
    http.expectOne(BASE).flush(WEEKS);
    http.expectOne((r) => r.url === `${BASE}/p2/2`).flush(review);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    return { http, fixture, el, render };
  }

  // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: mở bản mới nhất Đã nộp → gọi viewed
  it('gọi viewed khi mở bản mới nhất Đã nộp', async () => {
    const { http } = await open();
    const viewed = http.expectOne(`${BASE}/p2/2/viewed`);
    expect(viewed.request.method).toBe('POST');
    expect(viewed.request.body).toEqual({ number: 1 });
    viewed.flush({ ...REVIEW, status: 'Viewed' });
  });

  // @ADR-f09-review-tuan-006: bản cũ (?ban) hoặc review đã xem → không gọi viewed
  it('không gọi viewed khi xem bản cũ', async () => {
    const { http } = await open({ ...REVIEW, number: 1, latestNumber: 2, versions: [{ number: 1, submittedAt: REVIEW.submittedAt }, { number: 2, submittedAt: REVIEW.submittedAt }] }, '1');
    http.expectNone(`${BASE}/p2/2/viewed`);
  });

  it('hiện tiêu đề, bảng số liệu, ghi chú, stress, link và chọn tuần theo prototype', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    const text = el.textContent!;
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Hoàng Minh Đức');
    expect(text).toContain('Phase 2: Accumulation 2, tuần 2/4 (17–23/11).');
    expect(text).toContain('Stress tuần: 4/10');
    expect(el.querySelector('.link .mark')?.textContent?.trim()).toBe('Mở được');
    expect(text).toContain('4 (Push 2 lưu dở)');
    expect(text).toContain('10.840 (6/7 ngày)');
    expect(text).toContain('CN 22/11');
    expect(text).toContain('Push 2, 3/5 bài');
    expect(text).toContain('7,0');
    expect(text).toContain('24 kg × 10');
    expect(text).toContain('648 → 650 kg');
    expect(text).toContain('+0,3%');
    expect(text).toContain('Cập nhật giáo án từ tuần 3. Mở Soạn giáo án sau khi gửi, thay đổi có ngày hiệu lực 24/11.');
    const weeks = [...el.querySelectorAll<HTMLButtonElement>('[aria-label="Chọn tuần"] button')];
    expect(weeks.map((b) => b.textContent?.trim())).toEqual(['Tuần 1', 'Tuần 2', 'Tuần 3']);
    expect(weeks[1].getAttribute('aria-pressed')).toBe('true');
    expect(weeks[2].disabled).toBe(true);
    const steps = [...el.querySelectorAll('ol.steps li')];
    expect(steps[2].classList).toContain('now');
    expect(steps[2].textContent).toContain('Đã xem');
  });

  // BUG-04: phase còn nhận phiên bản từ đầu tuần n+1 → hiện lối tắt kèm ngày hiệu lực; phase đã kết thúc / ngày đã qua → ẩn
  it('chỉ hiện "Cập nhật giáo án từ tuần sau" khi phase còn nhận được phiên bản từ ngày đó', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    expect(el.querySelector('label.check')?.textContent).toContain('Cập nhật giáo án từ tuần 3. Mở Soạn giáo án sau khi gửi, thay đổi có ngày hiệu lực 24/11.');
  });

  it('ẩn "Cập nhật giáo án từ tuần sau" khi phase không nhận phiên bản mới (đã kết thúc)', async () => {
    const { http, el, render } = await open({ ...REVIEW, planUpdateFrom: null });
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed', planUpdateFrom: null });
    await render();
    expect(el.textContent).not.toContain('Cập nhật giáo án từ tuần');
    expect(el.querySelector('button.send')).not.toBeNull();
  });

  // @BR-f09-review-tuan-040: gửi phản hồi theo tuần
  it('gửi phản hồi với nhận xét tuần', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    const area = el.querySelector<HTMLTextAreaElement>('#fbw')!;
    area.value = 'Tuần tốt.';
    area.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button.send')!.click();
    const req = http.expectOne(`${BASE}/p2/2/response`);
    expect(req.request.body).toEqual({ number: 1, weekComment: 'Tuần tốt.', exercises: [], internalNote: null });
    req.flush({ ...REVIEW, status: 'Responded', response: { weekComment: 'Tuần tốt.', exercises: [], internalNote: null, at: '2026-11-23T03:00:00Z', by: 'c1' } });
    await render();
    expect(el.textContent).toContain('Đã gửi phản hồi. Học viên xem được trên trang Tiến độ.');
    expect(el.querySelector('button.send')).toBeNull();
  });

  it('gửi phản hồi theo bài và ghi chú nội bộ', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    [...el.querySelectorAll<HTMLButtonElement>('[role="tab"]')][1].click();
    await render();
    const fbe = el.querySelector<HTMLTextAreaElement>('#fbe')!;
    fbe.value = 'Hạ ghế 1 nấc.';
    fbe.dispatchEvent(new Event('input'));
    const nb = el.querySelector<HTMLTextAreaElement>('#nb')!;
    nb.value = 'Theo dõi vai trái.';
    nb.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button.send')!.click();
    const req = http.expectOne(`${BASE}/p2/2/response`);
    expect(req.request.body).toEqual({
      number: 1, weekComment: null, exercises: [{ exerciseId: 'e1', comment: 'Hạ ghế 1 nấc.' }], internalNote: 'Theo dõi vai trái.',
    });
    req.flush({ ...REVIEW, status: 'Responded' });
  });

  // @BR-f09-review-tuan-041: ô nhận xét / ghi chú nội bộ tối đa 2000 ký tự
  it('giới hạn 2000 ký tự cho nhận xét và ghi chú nội bộ', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    expect(el.querySelector('#fbw')?.getAttribute('maxlength')).toBe('2000');
    expect(el.querySelector('#nb')?.getAttribute('maxlength')).toBe('2000');
  });

  // lỗi nghiệp vụ nằm ở ProblemDetails.title (ResultExtensions) — 409 review.stale hiện câu + nút Tải lại
  it('hiện title của ProblemDetails khi gửi phản hồi lỗi 409', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    el.querySelector<HTMLButtonElement>('button.send')!.click();
    http.expectOne(`${BASE}/p2/2/response`).flush({ title: 'Review đã có bản mới, hãy tải lại.', type: 'review.stale', code: 'review.stale' }, { status: 409, statusText: 'Conflict' });
    await render();
    const alert = el.querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('Review đã có bản mới, hãy tải lại.');
    expect(alert?.querySelector('button')?.textContent?.trim()).toBe('Tải lại');
  });

  // BUG-11: lỗi kiểm tra dữ liệu (400) là câu báo thường — không kèm "Tải lại" (tải lại không sửa được lỗi nhập)
  it('hiện lỗi kiểm tra (400) như câu báo thường, không kèm nút Tải lại', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    el.querySelector<HTMLButtonElement>('button.send')!.click();
    http.expectOne(`${BASE}/p2/2/response`).flush({ title: 'Cần ít nhất một nhận xét.', code: 'review.feedback_empty' }, { status: 400, statusText: 'Bad Request' });
    await render();
    let alert = el.querySelector('[role="alert"]');
    expect(alert?.textContent?.trim()).toBe('Cần ít nhất một nhận xét.');
    expect(alert?.querySelector('button')).toBeNull();

    el.querySelector<HTMLButtonElement>('button.ask-btn')!.click();
    await render();
    el.querySelector<HTMLButtonElement>('button.ask-send')!.click();
    http.expectOne(`${BASE}/p2/2/more-info`).flush({ title: 'Chọn ít nhất một mục cần bổ sung.', code: 'review.items_empty' }, { status: 400, statusText: 'Bad Request' });
    await render();
    alert = el.querySelector('[role="alert"]');
    expect(alert?.textContent?.trim()).toBe('Chọn ít nhất một mục cần bổ sung.');
    expect(alert?.querySelector('button')).toBeNull();
  });

  it('bỏ qua phản hồi muộn của tuần đã rời đi', async () => {
    const http = configure();
    const fixture = TestBed.createComponent(ReviewPageComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p2');
    fixture.componentRef.setInput('tuan', '1');
    fixture.detectChanges();
    const oldList = http.expectOne(BASE);
    const old = http.expectOne(`${BASE}/p2/1`);
    fixture.componentRef.setInput('tuan', '2');
    fixture.detectChanges();
    http.expectOne(BASE).flush(WEEKS);
    http.expectOne(`${BASE}/p2/2`).flush({ ...REVIEW, status: 'Viewed' });
    oldList.flush([]);
    old.flush({ ...REVIEW, week: 1, status: 'Viewed' });
    await settle();
    fixture.detectChanges();
    expect(fixture.componentInstance.review()?.week).toBe(2);
    expect(fixture.componentInstance.weeks()).toHaveLength(3);
  });

  // @BR-f09-review-tuan-044: yêu cầu bổ sung với các mục đã chọn
  it('gửi yêu cầu bổ sung', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    el.querySelector<HTMLButtonElement>('button.ask-btn')!.click();
    await render();
    expect(el.querySelector('fieldset.ask')?.textContent).toContain('Thêm check-in thứ Sáu 20/11');
    el.querySelector<HTMLButtonElement>('button.ask-send')!.click();
    const req = http.expectOne(`${BASE}/p2/2/more-info`);
    expect(req.request.body).toEqual({ number: 1, items: ['Thêm check-in thứ Sáu 20/11'] });
    req.flush({ ...REVIEW, status: 'NeedsMoreInfo' });
    await render();
    expect(el.textContent).toContain('Đã gửi yêu cầu bổ sung. Review chuyển sang Cần bổ sung và chờ học viên nộp lại bản mới.');
    expect([...el.querySelectorAll('ol.steps li')][3].textContent).toContain('Cần bổ sung');
  });

  // @BR-f09-review-tuan-045: tối đa 10 mục → chỉ chọn sẵn 10 gợi ý đầu, còn lại bỏ chọn
  it('chỉ chọn sẵn tối đa 10 gợi ý', async () => {
    const suggestions = Array.from({ length: 12 }, (_, i) => `Gợi ý ${i + 1}`);
    const { http, el, render } = await open({ ...REVIEW, suggestions });
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, suggestions, status: 'Viewed' });
    await render();
    el.querySelector<HTMLButtonElement>('button.ask-btn')!.click();
    await render();
    const boxes = [...el.querySelectorAll<HTMLInputElement>('fieldset.ask input[type=checkbox]')];
    expect(boxes.length).toBe(12);
    expect(boxes.filter((b) => b.checked).length).toBe(10);
    expect(boxes[10].checked).toBe(false);
    el.querySelector<HTMLButtonElement>('button.ask-send')!.click();
    const req = http.expectOne(`${BASE}/p2/2/more-info`);
    expect(req.request.body.items).toEqual(suggestions.slice(0, 10));
    req.flush({ ...REVIEW, status: 'NeedsMoreInfo' });
  });

  // @BR-f14-chinh-hanh-vi-nho-012: "Đã nhận xét: …" theo thứ tự bài của tuần, bỏ nhận xét trống
  it('lists exercises that already have a comment', async () => {
    const two: AdminReview = { ...REVIEW, exercises: [{ exerciseId: 'e1', name: 'Machine shoulder press' }, { exerciseId: 'e2', name: 'Lat pulldown' }] };
    const { http, el, render } = await open(two);
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...two, status: 'Viewed' });
    await render();
    [...el.querySelectorAll<HTMLButtonElement>('[role="tab"]')][1].click(); // "Theo bài"
    await render();
    expect(el.querySelector('.commented')).toBeNull();
    const select = el.querySelector<HTMLSelectElement>('#exs')!;
    const names = [...select.options].map((o) => o.textContent?.trim());
    select.value = select.options[1].value; select.dispatchEvent(new Event('change')); await render();
    const fbe = () => el.querySelector<HTMLTextAreaElement>('#fbe')!;
    fbe().value = 'Tốt'; fbe().dispatchEvent(new Event('input')); await render();
    select.value = select.options[0].value; select.dispatchEvent(new Event('change')); await render();
    fbe().value = '   '; fbe().dispatchEvent(new Event('input')); await render();
    expect(el.querySelector('.commented')?.textContent?.trim()).toBe(`Đã nhận xét: ${names[1]}`);
    fbe().value = 'Ổn'; fbe().dispatchEvent(new Event('input')); await render();
    expect(el.querySelector('.commented')?.textContent?.trim()).toBe(`Đã nhận xét: ${names[0]}, ${names[1]}`);
  });

  // @ADR-f14-chinh-hanh-vi-nho-011: nút đánh dấu nằm cùng hàng với link
  it('puts the mark buttons on the same row as the link', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    const row = el.querySelector('.link-row')!;
    expect(row.querySelector(':scope > a.link')).not.toBeNull();
    expect(row.querySelector(':scope > .marks')).not.toBeNull();
  });

  // @BR-f09-review-tuan-052: đánh dấu link
  it('đánh dấu link chưa cấp quyền', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    const btn = [...el.querySelectorAll<HTMLButtonElement>('.marks button')].find((b) => b.textContent?.trim() === 'Chưa cấp quyền')!;
    btn.click();
    const req = http.expectOne((r) => r.method === 'PUT' && r.url === `${BASE}/p2/2/links`);
    expect(req.request.body).toEqual({ number: 1, key: 'photo', mark: 'NoAccess' });
    btn.click(); // đang gửi → không gửi lần hai (verify ở afterEach)
    req.flush({ ...REVIEW, status: 'Viewed', links: [{ ...REVIEW.links[0], mark: 'NoAccess' }] });
    await render();
    expect(el.querySelector('.link .mark')?.textContent?.trim()).toBe('Chưa cấp quyền');
  });

  // BUG-03 @BR-f09-review-tuan-052 @ADR-f09-review-tuan-007: đánh dấu "Chưa cấp quyền" khi khung yêu cầu bổ sung đang mở → gợi ý mới hiện ngay,
  // mục đã chọn / bỏ chọn và mục tự thêm giữ nguyên
  it('thêm ngay gợi ý mới vào khung yêu cầu bổ sung đang mở sau khi đánh dấu link', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ ...REVIEW, status: 'Viewed' });
    await render();
    el.querySelector<HTMLButtonElement>('button.ask-btn')!.click();
    await render();
    el.querySelector<HTMLInputElement>('fieldset.ask input[type=checkbox]')!.click();
    const extra = el.querySelector<HTMLInputElement>('input[aria-label="Thêm mục khác"]')!;
    extra.value = 'Gửi thêm video Squat';
    extra.dispatchEvent(new Event('input'));
    [...el.querySelectorAll<HTMLButtonElement>('fieldset.ask button')].find((b) => b.textContent?.trim() === 'Thêm')!.click();
    await render();

    [...el.querySelectorAll<HTMLButtonElement>('.marks button')].find((b) => b.textContent?.trim() === 'Chưa cấp quyền')!.click();
    http.expectOne((r) => r.method === 'PUT' && r.url === `${BASE}/p2/2/links`).flush({
      ...REVIEW, status: 'Viewed', links: [{ ...REVIEW.links[0], mark: 'NoAccess' }],
      suggestions: ['Thêm check-in thứ Sáu 20/11', 'Cấp quyền xem ảnh bốn góc'],
    });
    await render();

    const rows = [...el.querySelectorAll<HTMLLabelElement>('fieldset.ask label.item')];
    expect(rows.map((l) => [l.textContent?.trim(), l.querySelector('input')!.checked])).toEqual([
      ['Thêm check-in thứ Sáu 20/11', false],
      ['Cấp quyền xem ảnh bốn góc', true],
      ['Gửi thêm video Squat', true],
    ]);
  });

  it('tuần chưa nộp (404) → câu trống', async () => {
    const http = configure();
    const fixture = TestBed.createComponent(ReviewPageComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p2');
    fixture.componentRef.setInput('tuan', '3');
    fixture.detectChanges();
    http.expectOne(BASE).flush(WEEKS);
    http.expectOne(`${BASE}/p2/3`).flush({ title: 'Review chưa được nộp.', code: 'review.not_submitted' }, { status: 404, statusText: 'Not Found' });
    await settle();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Học viên chưa nộp review tuần này.');
  });

  it('404 khác (phase / tuần không có) → không tìm thấy, không phải "chưa nộp"', async () => {
    const http = configure();
    const fixture = TestBed.createComponent(ReviewPageComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p9');
    fixture.componentRef.setInput('tuan', '2');
    fixture.detectChanges();
    http.expectOne(BASE).flush(WEEKS);
    http.expectOne(`${BASE}/p9/2`).flush({ title: 'Không tìm thấy phase.', code: 'phase.not_found' }, { status: 404, statusText: 'Not Found' });
    await settle();
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent;
    expect(text).toContain('Không tìm thấy review này.');
    expect(text).not.toContain('Học viên chưa nộp review tuần này.');
  });

  it('đánh dấu Đã xem lỗi → vẫn hiện review đã tải', async () => {
    const { http, el, render } = await open();
    http.expectOne(`${BASE}/p2/2/viewed`).flush({ title: 'Review đã có bản mới, hãy tải lại.', code: 'review.stale' }, { status: 409, statusText: 'Conflict' });
    await render();
    expect(el.textContent).toContain('Push 2 chủ nhật hết giờ nên còn 2 bài.');
    expect(el.querySelector('[role="alert"]')).toBeNull();
  });
});

// @ADR-f09-review-tuan-012: /hoc-vien/:id/review mở review cần xử lý
describe('ReviewEntryComponent', () => {
  it('chuyển tới review Đã nộp sớm nhất', async () => {
    const http = configure();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(ReviewEntryComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    http.expectOne(BASE).flush(WEEKS);
    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's1', 'review', 'p2', 2], { replaceUrl: true });
  });

  it('không có review → câu trống', async () => {
    const http = configure();
    const fixture = TestBed.createComponent(ReviewEntryComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    http.expectOne(BASE).flush([WEEKS[2]]);
    await settle();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Học viên chưa nộp review nào.');
  });
});
