import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { MyReviewList } from '../reviews/my-review.models';
import { ProgressPageComponent } from './progress-page.component';

const LIST: MyReviewList = {
  weeks: [
    { phaseId: 'p2', phaseName: 'Phase 2', week: 2, from: '2026-11-17', to: '2026-11-23', deadline: '2026-11-23T23:59:59+07:00', status: 'Draft', late: false, submittedAt: null, respondedAt: null },
    { phaseId: 'p2', phaseName: 'Phase 2', week: 1, from: '2026-11-10', to: '2026-11-16', deadline: '2026-11-16T23:59:59+07:00', status: 'Responded', late: false,
      submittedAt: '2026-11-16T12:00:00Z', respondedAt: '2026-11-17T13:15:00Z' },
  ],
  feedback: [{ phaseId: 'p2', phaseName: 'Phase 2', week: 1, respondedAt: '2026-11-17T13:15:00Z', weekComment: 'Cân giảm đúng nhịp.', exercises: [] }],
};

describe('ProgressPageComponent (HV07 phần F09)', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    // 10:00 ngày 23/11/2026 giờ Việt Nam — hạn review tuần 2 là hôm nay
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-11-23T03:00:00Z'));
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  function render(list: MyReviewList, conclusions: unknown[] = []) {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews')).flush(list);
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush(conclusions);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  // @BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026: tuần mới nhất trước, trạng thái, phản hồi của coach (prototype HvTienDo)
  it('Review các tuần + Phản hồi của coach + kết luận phase', () => {
    const el = render(LIST, [{ phaseName: 'Phase 1', startDate: '2026-10-13', endedOn: '2026-11-09', conclusion: 'Giảm 0,9 kg.' }]);
    const text = el.textContent!;
    expect(el.querySelector('h1')?.textContent).toBe('Tiến độ');
    expect(text).toContain('Tuần 2, phase 2');
    expect(text).toContain('Hạn 23:59 hôm nay');
    expect(text).toContain('Nháp');
    expect(text).toContain('Nộp 16/11, coach phản hồi 17/11');
    expect(text).toContain('Cân giảm đúng nhịp.');
    expect(text).toContain('Kết luận phase 1');
    expect(text).toContain('Coach tổng kết 09/11');

    const cards = [...el.querySelectorAll<HTMLAnchorElement>('section[aria-labelledby="h-rv"] a.card')];
    expect(cards.map((a) => a.querySelector('.t')?.textContent)).toEqual(['Tuần 2, phase 2', 'Tuần 1, phase 2']);
    expect(cards[0].getAttribute('href')).toBe('/review/p2/2');

    // phản hồi mới nhất trước, thẻ mới nhất nền soft
    const articles = [...el.querySelectorAll('section[aria-labelledby="h-fb"] article')];
    expect(articles.map((a) => a.querySelector('.ft')?.textContent)).toEqual(['Tuần 1 phase 2, 17/11', 'Kết luận phase 1, 09/11']);
    expect(articles[0].classList.contains('latest')).toBe(true);
    expect(articles[1].classList.contains('latest')).toBe(false);
  });

  // @BR-f09-review-tuan-008: nộp sau hạn → dòng phụ có "trễ"; hạn khác ngày → "Hạn dd/MM HH:mm"; nhận xét bài theo tên bài
  it('shows late submissions, other-day deadlines and exercise comments', () => {
    const el = render({
      weeks: [
        { phaseId: 'p2', phaseName: 'Phase 2', week: 3, from: '2026-11-24', to: '2026-11-30', deadline: '2026-11-24T20:00:59+07:00', status: 'NotSubmitted', late: false, submittedAt: null, respondedAt: null },
        { phaseId: 'p2', phaseName: 'Phase 2', week: 1, from: '2026-11-10', to: '2026-11-16', deadline: '2026-11-16T23:59:59+07:00', status: 'Submitted', late: true,
          submittedAt: '2026-11-17T01:00:00Z', respondedAt: null },
      ],
      feedback: [{ phaseId: 'p2', phaseName: 'Phase 2', week: 1, respondedAt: '2026-11-18T01:00:00Z', weekComment: null,
        exercises: [{ name: 'Incline dumbbell press', comment: 'Đủ 10 reps set đầu thì lên 26 kg.' }] }],
    });
    const text = el.textContent!;
    expect(text).toContain('Hạn 24/11 20:00');
    expect(text).toContain('Chưa nộp');
    expect(text).toContain('Nộp 17/11, trễ');
    expect(text).toContain('Đã nộp');
    expect(text).toContain('Incline dumbbell press: Đủ 10 reps set đầu thì lên 26 kg.');
  });

  it('shows empty states when there is nothing yet', () => {
    const text = render({ weeks: [], feedback: [] }).textContent!;
    expect(text).toContain('Chưa có tuần nào tới hạn review.');
    expect(text).toContain('Coach chưa phản hồi review nào.');
  });

  it('shows conclusions without the empty-weeks text', () => {
    const text = render({ weeks: [], feedback: [] }, [{ phaseName: 'Phase 1', startDate: '2026-10-13', endedOn: '2026-11-09', conclusion: 'Giảm 0,9 kg.' }]).textContent!;
    expect(text).toContain('Kết luận phase 1');
    expect(text).not.toContain('Chưa có tuần nào tới hạn review.');
  });

  it('keeps the review list when phase conclusions fail to load', () => {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews')).flush(LIST);
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Tuần 2, phase 2');
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Không tải được kết luận phase. Thử lại sau.');
  });

  it('shows the server message when loading fails', () => {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews'))
      .flush({ title: 'Không tìm thấy học viên.' }, { status: 404, statusText: 'Not Found' });
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush([]);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('Không tìm thấy học viên.');
  });
});
