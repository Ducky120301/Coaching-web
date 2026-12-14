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

const EMPTY_PROGRESS = { today: '2026-11-23', programStart: null, phases: [], trend: { weeks: [], remarks: { weight: null, steps: null, sleep: null } }, milestones: [] };
const TREND = {
  ...EMPTY_PROGRESS,
  trend: {
    weeks: [
      { phaseNumber: 1, week: 1, weight: 73.8, steps: 8900, sleep: null },
      { phaseNumber: 2, week: 2, weight: 72.4, steps: 10840, sleep: 7.1 },
    ],
    remarks: { weight: 'Giảm 1,4 kg so với 1 tuần trước.', steps: 'Tăng 1.940 bước so với 1 tuần trước.', sleep: null },
  },
};
const PROGRESS = {
  ...EMPTY_PROGRESS,
  programStart: '2026-10-13',
  phases: [
    { number: 1, name: 'Accumulation 1', stage: 'Ended', start: '2026-10-13', end: '2026-11-09', weeks: 4, week: null, overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: false },
    { number: 2, name: 'Accumulation 2', stage: 'Running', start: '2026-11-10', end: '2026-12-07', weeks: 4, week: 2, overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: true },
    { number: 3, name: 'Intensification', stage: 'Scheduled', start: '2026-12-08', end: null, weeks: 4, week: null, overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: false },
  ],
};
const MILESTONES = {
  ...EMPTY_PROGRESS,
  milestones: [
    { effectiveDate: '2026-11-24', kind: 'Changed', lines: ['Machine shoulder press: 3 → 4 set'], createdOn: '2026-11-23' },
    { effectiveDate: '2026-11-10', kind: 'Published', lines: ['Phát hành phase 2: Accumulation 2.'], createdOn: null },
  ],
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

  function render(list: MyReviewList, conclusions: unknown[] = [], progress: unknown = EMPTY_PROGRESS) {
    return renderFixture(list, conclusions, progress).nativeElement as HTMLElement;
  }

  function renderFixture(list: MyReviewList, conclusions: unknown[] = [], progress: unknown = EMPTY_PROGRESS) {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews')).flush(list);
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush(conclusions);
    http.expectOne((r) => r.url.endsWith('/api/client/me/progress')).flush(progress as object);
    fixture.detectChanges();
    return fixture;
  }

  // @BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026: tuần mới nhất trước, trạng thái, phản hồi của coach (prototype HvTienDo)
  it('Review các tuần + Phản hồi của coach + kết luận phase', () => {
    const el = render(LIST, [{ phaseName: 'Phase 1', startDate: '2026-10-13', endedOn: '2026-11-09', conclusion: 'Giảm 0,9 kg.' }]);
    const text = el.textContent!;
    expect(el.querySelector('h1')?.textContent).toBe('Tiến độ');
    expect(text).toContain('Tuần 2, Phase 2');
    expect(text).toContain('Hạn 23:59 hôm nay');
    expect(text).toContain('Nháp');
    expect(text).toContain('Nộp 16/11, coach phản hồi 17/11');
    expect(text).toContain('Cân giảm đúng nhịp.');
    expect(text).toContain('Kết luận Phase 1');
    expect(text).toContain('Coach tổng kết 09/11');

    const cards = [...el.querySelectorAll<HTMLAnchorElement>('section[aria-labelledby="h-rv"] a.card')];
    expect(cards.map((a) => a.querySelector('.t')?.textContent)).toEqual(['Tuần 2, Phase 2', 'Tuần 1, Phase 2']);
    expect(cards[0].getAttribute('href')).toBe('/review/p2/2');

    // phản hồi mới nhất trước, thẻ mới nhất nền soft
    const articles = [...el.querySelectorAll('section[aria-labelledby="h-fb"] article')];
    expect(articles.map((a) => a.querySelector('.ft')?.textContent)).toEqual(['Tuần 1 Phase 2, 17/11', 'Kết luận Phase 1, 09/11']);
    expect(articles[0].classList.contains('latest')).toBe(true);
    expect(articles[1].classList.contains('latest')).toBe(false);
  });

  // PO F14 fix: tên phase hiển thị nguyên văn, không hạ chữ đầu
  it('shows the phase name verbatim ("QA Phase 1")', () => {
    const el = render(
      { weeks: [{ phaseId: 'q1', phaseName: 'QA Phase 1', week: 1, from: '2026-11-10', to: '2026-11-16', deadline: '2026-11-16T23:59:59+07:00', status: 'Responded', late: false, submittedAt: '2026-11-16T12:00:00Z', respondedAt: '2026-11-17T13:15:00Z' }],
        feedback: [{ phaseId: 'q1', phaseName: 'QA Phase 1', week: 1, respondedAt: '2026-11-17T13:15:00Z', weekComment: 'Ok.', exercises: [] }] },
      [{ phaseName: 'QA Phase 1', startDate: '2026-10-13', endedOn: '2026-11-09', conclusion: 'Tốt.' }]);
    const text = el.textContent!;
    expect(text).toContain('Tuần 1, QA Phase 1');
    expect(text).toContain('Tuần 1 QA Phase 1, 17/11');
    expect(text).toContain('Kết luận QA Phase 1');
    expect(text).not.toContain('qA Phase');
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
    expect(text).toContain('Kết luận Phase 1');
    expect(text).not.toContain('Chưa có tuần nào tới hạn review.');
  });

  it('keeps the review list when phase conclusions fail to load', () => {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews')).flush(LIST);
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne((r) => r.url.endsWith('/api/client/me/progress')).flush(EMPTY_PROGRESS);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Tuần 2, Phase 2');
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Không tải được kết luận phase. Thử lại sau.');
  });

  it('shows the server message when loading fails', () => {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews'))
      .flush({ title: 'Không tìm thấy học viên.' }, { status: 404, statusText: 'Not Found' });
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush([]);
    http.expectOne((r) => r.url.endsWith('/api/client/me/progress')).flush(EMPTY_PROGRESS);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('Không tìm thấy học viên.');
  });

  // @BR-f13-tien-do-hoc-vien-001 @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-008: dòng chương trình + ba thẻ phase
  it('hiện dòng chương trình và thẻ các phase', () => {
    const el = render(LIST, [], PROGRESS);
    expect(el.querySelector('header p')!.textContent).toBe('Chương trình bắt đầu 13/10/2026.');
    const cards = [...el.querySelectorAll('ol[aria-label="Các phase"] > li')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim());
    expect(cards).toEqual(['Phase 1, 13/10–09/11 Accumulation 1 Đã kết thúc', 'Phase 2, 10/11–07/12 Accumulation 2 Đang chạy, tuần 2/4', 'Phase 3, từ 08/12 Intensification']);
    expect(el.querySelector('ol[aria-label="Các phase"] > li.current')!.textContent).toContain('Accumulation 2');
  });

  // @BR-f13-tien-do-hoc-vien-009: chưa có phase → câu coach đang chuẩn bị, không dòng chương trình
  it('chưa có phase → "Coach đang chuẩn bị giáo án."', () => {
    const el = render(LIST, [], EMPTY_PROGRESS);
    expect(el.querySelector('header p')).toBeNull();
    expect(el.querySelector('ol[aria-label="Các phase"]')).toBeNull();
    expect(el.textContent).toContain('Coach đang chuẩn bị giáo án.');
  });

  // @BR-f13-tien-do-hoc-vien-010 @BR-f13-tien-do-hoc-vien-012 @BR-f13-tien-do-hoc-vien-013 @BR-f13-tien-do-hoc-vien-014 @ADR-f13-tien-do-hoc-vien-006: cột, nhãn, nhận xét, đổi chỉ số
  it('biểu đồ trung bình theo tuần', () => {
    const fixture = renderFixture(LIST, [], TREND);
    const el: HTMLElement = fixture.nativeElement;
    const sec = el.querySelector('section[aria-labelledby="h-chart"]')!;
    expect([...sec.querySelectorAll('.lbl span')].map((s) => s.textContent)).toEqual(['P1 T1', 'P2 T2']);
    expect([...sec.querySelectorAll('.bar .v')].map((s) => s.textContent)).toEqual(['73,8', '72,4']);
    expect(sec.querySelector('.note')!.textContent).toBe('Giảm 1,4 kg so với 1 tuần trước.');
    (sec.querySelectorAll('[role="tab"]')[2] as HTMLButtonElement).click();
    fixture.detectChanges();
    expect([...sec.querySelectorAll('.bar .v')].map((s) => s.textContent)).toEqual(['–', '7,1']);
    expect(sec.querySelector('.note')).toBeNull();
    expect(sec.querySelectorAll('[role="tab"]')[2].getAttribute('aria-selected')).toBe('true');
  });

  it('chưa có tuần → câu trống', () => {
    const el = render(LIST, [], EMPTY_PROGRESS);
    expect(el.querySelector('section[aria-labelledby="h-chart"]')!.textContent).toContain('Chưa có tuần tập nào để vẽ biểu đồ.');
  });

  // @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018 @BR-f13-tien-do-hoc-vien-019: mốc mới nhất trước, không có "Lý do"
  it('thay đổi giáo án', () => {
    const el = render(LIST, [], MILESTONES);
    const items = [...el.querySelectorAll('section[aria-labelledby="h-ch"] li')].map((li) => [...li.querySelectorAll('span')].map((s) => s.textContent));
    expect(items).toEqual([
      ['Hiệu lực từ 24/11', 'Machine shoulder press: 3 → 4 set', 'Coach sửa 23/11.'],
      ['Hiệu lực từ 10/11', 'Phát hành phase 2: Accumulation 2.'],
    ]);
    expect(el.textContent).not.toContain('Lý do');
  });

  it('chưa có mốc → câu trống', () => {
    const el = render(LIST, [], EMPTY_PROGRESS);
    expect(el.querySelector('section[aria-labelledby="h-ch"]')!.textContent).toContain('Chưa có thay đổi giáo án.');
  });

  it('lỗi tải tiến độ không che phần review', () => {
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    http.expectOne('/api/client/me/reviews').flush(LIST);
    http.expectOne('/api/client/me/phase-conclusions').flush([]);
    http.expectOne('/api/client/me/progress').flush(null, { status: 500, statusText: 'x' }); // không ProblemDetails → câu mặc định
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[role="alert"]')!.textContent).toBe('Không tải được tiến độ. Thử lại sau.');
    expect(el.textContent).toContain('Review các tuần');
    expect(el.querySelector('section[aria-labelledby="h-ch"]')).toBeNull();
  });
});
