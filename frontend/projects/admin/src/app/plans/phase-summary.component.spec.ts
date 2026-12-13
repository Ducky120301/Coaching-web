import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PhaseSummaryComponent } from './phase-summary.component';
import { PhaseSummaryView } from './phase-summary.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const SUMMARY = '/api/admin/phases/p2/summary';

const running: PhaseSummaryView = {
  id: 'p2', studentId: 's1', studentName: 'Đỗ Khánh Linh', coachingStatus: 'Active', name: 'Phase 2', status: 'Running', version: 'v1',
  today: '2026-11-23', startDate: '2026-10-29', endDate: '2026-11-26', weeks: 4, weekOf: 4, pausedSince: null, endedOn: null,
  results: [
    { metric: 'weight', target: null, targetText: 'Giảm 0,5–1 kg', start: 58.4, end: 57.6, planned: null, completed: null, verdict: 'NotEvaluated' },
    { metric: 'sessions', target: null, targetText: null, start: null, end: null, planned: 20, completed: 19, verdict: 'NotMet' },
    { metric: 'sleep', target: { kind: 'AtLeast', from: 7, to: null }, targetText: null, start: 6.5, end: 6.7, planned: null, completed: null, verdict: 'NotMet' },
  ],
  conclusion: null, nextPhaseNote: null,
  nextPhase: { id: 'p3', name: 'Phase 3', status: 'Scheduled', startDate: '2026-11-27', weeks: 6, sessionsPerWeek: 4 },
  history: [
    { occurredAt: '2026-10-27T08:20:00+00:00', action: 'phase.published', from: 'Draft', to: 'Scheduled', actorName: 'Coach', bySystem: false,
      reason: null, versionNumber: null, effectiveDate: null, label: 'Phát hành', weeksAdded: null, previousEnd: null, newEnd: null, pausedDays: null,
      previousStart: null, newStart: null },
    { occurredAt: '2026-10-28T17:00:00+00:00', action: 'phase.activated', from: 'Scheduled', to: 'Running', actorName: 'Hệ thống', bySystem: true,
      reason: null, versionNumber: null, effectiveDate: null, label: 'Bắt đầu chạy', weeksAdded: null, previousEnd: null, newEnd: null, pausedDays: null,
      previousStart: null, newStart: null },
  ],
};

describe('PhaseSummaryComponent', () => {
  async function setup(summary: PhaseSummaryView = running) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseSummaryComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p2');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(SUMMARY).flush(summary);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const text = (selector: string) => el.querySelector(selector)?.textContent?.trim();
    return { fixture, http, el, render, text };
  }

  // prototype AdChuyenPhase: tiêu đề, dòng phụ, chip, bảng kết quả, ô kết luận + ghi chú, phase kế tiếp, xử lý phase, lịch sử (mới → cũ)
  it('renders the summary like the prototype', async () => {
    const { el, text } = await setup();

    expect(text('h1')).toBe('Tổng kết Phase 2');
    expect(text('.lead')).toBe('Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày.');
    expect(text('.badge')).toBe('Đang chạy, tuần 4/4');
    expect([...el.querySelectorAll('thead th')].map((th) => th.textContent?.trim())).toEqual(['Chỉ số', 'Chỉ tiêu', 'Đầu phase', 'Cuối phase', 'Đánh giá']);
    expect([...el.querySelectorAll('tbody tr')].map((tr) => [...tr.children].map((c) => c.textContent?.trim()))).toEqual([
      ['Cân nặng TB', 'Giảm 0,5–1 kg', '58,4 kg', '57,6 kg', '—'],
      ['Buổi hoàn thành', '20 buổi', '', '19/20', 'Chưa đạt'],
      ['Ngủ TB', 'Từ 7 giờ', '6,5 giờ', '6,7 giờ', 'Chưa đạt'],
    ]);
    expect(el.querySelector('label[for="kl"]')?.textContent?.trim()).toBe('Kết luận phase');
    expect(text('.hint')).toBe('Học viên thấy kết luận này trên trang Tiến độ.');
    expect(el.querySelector('label[for="ly"]')?.textContent?.trim()).toBe('Lý do và mục tiêu phase tiếp theo');
    expect(text('.next .next-name')).toBe('Phase 3');
    expect(text('.next .next-meta')).toBe('Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần.');
    expect(text('legend')).toBe('Xử lý Phase 2');
    expect([...el.querySelectorAll('.opt-title')].map((t) => t.textContent?.trim())[0]).toBe('Kết thúc hôm nay 23/11');
    expect([...el.querySelectorAll('.opt-desc')].map((t) => t.textContent?.trim())[0]).toBe('Phase 3 tự chạy từ 27/11.');
    expect(text('button.cta')).toBe('Lưu tổng kết và kết thúc phase');
    expect([...el.querySelectorAll('.history li')].map((li) => li.textContent?.trim())).toEqual([
      '29/10 00:00 Đang chạy · Hệ thống', '27/10 15:20 Đã lên lịch, coach phát hành · Coach',
    ]);
  });

  // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007: gửi kết luận + lý do / mục tiêu; câu báo theo prototype; nạp lại
  it('ends the phase with the conclusion and the next phase note', async () => {
    const { el, http, render, text } = await setup();
    const kl = el.querySelector('#kl') as HTMLTextAreaElement;
    kl.value = '  Giảm 0,8 kg và 2 cm vòng eo  ';
    kl.dispatchEvent(new Event('input'));
    const ly = el.querySelector('#ly') as HTMLTextAreaElement;
    ly.value = 'Chuyển sang Lean bulk 6 tuần';
    ly.dispatchEvent(new Event('input'));

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' });
    expect(req.request.body).toEqual({
      version: 'v1', nextStart: null, reason: null, conclusion: 'Giảm 0,8 kg và 2 cm vòng eo', nextPhaseNote: 'Chuyển sang Lean bulk 6 tuần',
    });
    req.flush({
      phase: { id: 'p2', status: 'Ended', endedOn: '2026-11-23' },
      next: { phaseId: 'p3', phaseName: 'Phase 3', startDate: '2026-11-24', keptScheduledStart: false, overlapsPhaseName: null },
    });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, status: 'Ended', endedOn: '2026-11-23', weekOf: null,
      conclusion: { conclusion: 'Giảm 0,8 kg và 2 cm vòng eo', updatedAt: '2026-11-23T02:00:00+00:00', updatedBy: 'Coach' } });
    await render();

    expect(text('[role="status"]')).toBe('Đã lưu tổng kết. Phase 2 kết thúc 23/11, Phase 3 chạy từ 24/11.');
    expect(el.querySelector('fieldset')).toBeNull();
    expect((el.querySelector('#kl') as HTMLTextAreaElement).value).toBe('Giảm 0,8 kg và 2 cm vòng eo');
  });

  // @BR-f06a-phat-hanh-vong-doi-026: server giữ ngày hẹn → câu báo nêu ngày hẹn và phase bị trùng
  it('tells the truth when the server kept the booked start date', async () => {
    const { el, http, render, text } = await setup();

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).flush({
      phase: { id: 'p2', status: 'Ended', endedOn: '2026-11-23' },
      next: { phaseId: 'p3', phaseName: 'Phase 3', startDate: '2026-11-25', keptScheduledStart: true, overlapsPhaseName: 'Phase 4' },
    });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, status: 'Ended', endedOn: '2026-11-23', weekOf: null });
    await render();

    expect(text('[role="status"]')).toBe(
      'Đã lưu tổng kết. Phase 2 kết thúc 23/11. Phase 3 đang chạy từ ngày hẹn 25/11 vì bắt đầu hôm nay sẽ trùng ngày với Phase 4.');
  });

  // @BR-f10-chuyen-phase-002 (xung đột phiên bản): làm mới version nhưng giữ chữ coach đã gõ
  it('keeps the typed text when ending hits a version conflict', async () => {
    const { el, http, render, text } = await setup();
    const kl = el.querySelector('#kl') as HTMLTextAreaElement;
    kl.value = 'Kết luận đã gõ';
    kl.dispatchEvent(new Event('input'));
    const ly = el.querySelector('#ly') as HTMLTextAreaElement;
    ly.value = 'Mục tiêu đã gõ';
    ly.dispatchEvent(new Event('input'));

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' })
      .flush({ code: 'phase.version_conflict', title: 'Phase vừa được thay đổi.' }, { status: 409, statusText: 'Conflict' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, version: 'v2' });
    await render();

    expect(text('[role="alert"]')).toBe('Phase vừa được thay đổi.');
    expect((el.querySelector('#kl') as HTMLTextAreaElement).value).toBe('Kết luận đã gõ');
    expect((el.querySelector('#ly') as HTMLTextAreaElement).value).toBe('Mục tiêu đã gõ');
  });

  // @BR-f10-chuyen-phase-002: câu báo lỗi của server hiện nguyên văn
  it('shows the server message when ending is rejected', async () => {
    const { el, http, render, text } = await setup();

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' })
      .flush({ code: 'phase.conclusion_required', title: 'Nhập kết luận phase.' }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect(text('[role="alert"]')).toBe('Nhập kết luận phase.');
  });

  // @BR-f10-chuyen-phase-006: phase Đã kết thúc — chỉ kết quả, kết luận (sửa được), lịch sử
  it('lets the coach revise the conclusion of an ended phase', async () => {
    const ended: PhaseSummaryView = { ...running, status: 'Ended', endedOn: '2026-11-25', weekOf: null, nextPhaseNote: 'Lean bulk',
      conclusion: { conclusion: 'Đạt cân nặng', updatedAt: null, updatedBy: null } };
    const { el, http, render, text } = await setup(ended);
    expect(el.querySelector('fieldset')).toBeNull();
    expect(el.querySelector('.next')).toBeNull();
    expect(text('.note-text')).toBe('Lean bulk');
    expect(el.querySelector('.edited')).toBeNull();
    const kl = el.querySelector('#kl') as HTMLTextAreaElement;
    expect(kl.value).toBe('Đạt cân nặng');
    kl.value = 'Đạt cân nặng và vòng eo';
    kl.dispatchEvent(new Event('input'));

    (el.querySelector('button.save') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'PUT', url: '/api/admin/phases/p2/conclusion' });
    expect(req.request.body).toEqual({ conclusion: 'Đạt cân nặng và vòng eo' });
    req.flush({ conclusion: 'Đạt cân nặng và vòng eo', updatedAt: '2026-12-10T01:30:00+00:00', updatedBy: 'Coach' });
    await render();
    http.expectOne(SUMMARY).flush({ ...ended, conclusion: { conclusion: 'Đạt cân nặng và vòng eo', updatedAt: null, updatedBy: 'Coach' } });
    await render();

    expect(text('[role="status"]')).toBe('Đã lưu kết luận.');
  });

  // @BR-f10-chuyen-phase-029: dòng "Sửa lần cuối" theo giờ Việt Nam
  it('shows who last edited the conclusion and when', async () => {
    const { text } = await setup({ ...running, status: 'Ended', endedOn: '2026-11-25', weekOf: null,
      conclusion: { conclusion: 'Đạt', updatedAt: '2026-12-10T01:30:00+00:00', updatedBy: 'Coach' } });

    expect(text('.edited')).toBe('Sửa lần cuối 10/12 08:30 · Coach');
  });

  const option = (el: HTMLElement, title: string) =>
    [...el.querySelectorAll('label.opt')].find((l) => l.querySelector('.opt-title')?.textContent?.trim().startsWith(title))!;

  // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: chọn gia hạn → xem trước (kết thúc mới + phase bị lùi, câu prototype); gửi lại đúng đề xuất đã xem
  it('extends with the shift proposal the coach saw', async () => {
    const { el, http, render, text } = await setup();

    (option(el, 'Gia hạn').querySelector('input') as HTMLInputElement).click();
    await render();
    http.expectOne('/api/admin/phases/p2/extend-preview?weeks=1').flush({
      newEndDate: '2026-12-03', shifts: [{ phaseId: 'p3', name: 'Phase 3', previousStart: '2026-11-27', newStart: '2026-12-04' }],
    });
    await render();
    expect(option(el, 'Gia hạn').querySelector('.opt-title')?.textContent?.trim()).toBe('Gia hạn thêm 1 tuần');
    expect(option(el, 'Gia hạn').querySelector('.opt-desc')?.textContent?.trim()).toBe('Kết thúc 03/12. Phase 3 dời sang 04/12.');
    expect(text('button.cta')).toBe('Gia hạn Phase 2');

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/extend' });
    expect(req.request.body).toEqual({ version: 'v1', weeks: 1, reason: null, shifts: [{ phaseId: 'p3', newStart: '2026-12-04' }] });
    req.flush({ id: 'p2', endDate: '2026-12-03' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, weeks: 5, endDate: '2026-12-03' });
    await render();
    http.expectOne('/api/admin/phases/p2/extend-preview?weeks=1').flush({ newEndDate: '2026-12-10', shifts: [] });
    await render();

    expect(text('[role="status"]')).toBe('Đã gia hạn Phase 2 đến 03/12.');
  });

  // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-029: tạm dừng kèm lý do tuỳ chọn; câu prototype
  it('pauses the phase', async () => {
    const { el, http, render, text } = await setup();

    (option(el, 'Tạm dừng').querySelector('input') as HTMLInputElement).click();
    await render();
    expect(option(el, 'Tạm dừng').querySelector('.opt-desc')?.textContent?.trim()).toBe('Giữ lịch còn lại, coach xác nhận lịch khi tiếp tục.');
    const reason = el.querySelector('#reason') as HTMLTextAreaElement;
    reason.value = 'Chấn thương nhẹ';
    reason.dispatchEvent(new Event('input'));
    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/pause' });
    expect(req.request.body).toEqual({ version: 'v1', reason: 'Chấn thương nhẹ' });
    req.flush({ id: 'p2', status: 'Paused' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, status: 'Paused', pausedSince: '2026-11-23' });
    await render();

    expect(text('[role="status"]')).toBe('Đã tạm dừng Phase 2.');
    expect([...el.querySelectorAll('.opt-title')].map((t) => t.textContent?.trim()))
      .toEqual(['Kết thúc hôm nay 23/11', 'Tiếp tục hôm nay 23/11']);
  });

  // @BR-f10-chuyen-phase-019: tiếp tục chỉ gửi được sau khi coach tick đã xem lịch sau khi lùi
  it('resumes only after the coach confirms the shifted schedule', async () => {
    const { el, http, render, text } = await setup({ ...running, status: 'Paused', pausedSince: '2026-11-20' });

    (option(el, 'Tiếp tục').querySelector('input') as HTMLInputElement).click();
    await render();
    http.expectOne('/api/admin/phases/p2/resume-preview').flush({
      resumeOn: '2026-11-23', pausedDays: 3, newEndDate: '2026-11-29', remainingSessions: [{ date: '2026-11-24', name: 'Push' }], shifts: [],
    });
    await render();
    expect(option(el, 'Tiếp tục').querySelector('.opt-desc')?.textContent?.trim()).toBe('Dừng 3 ngày. Kết thúc 29/11, còn 1 buổi.');
    expect([...el.querySelectorAll('.schedule li')].map((li) => li.textContent?.trim())).toEqual(['24/11 · Push']);
    expect((el.querySelector('button.cta') as HTMLButtonElement).disabled).toBe(true);

    (el.querySelector('label.confirm input') as HTMLInputElement).click();
    await render();
    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/resume' });
    expect(req.request.body).toEqual({ version: 'v1', scheduleConfirmed: true, reason: null, shifts: [] });
    req.flush({ id: 'p2', status: 'Running', endDate: '2026-11-29' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, endDate: '2026-11-29' });
    await render();

    expect(text('[role="status"]')).toBe('Đã tiếp tục Phase 2, kết thúc 29/11.');
  });

  // @NFR-f10-chuyen-phase-003: đề xuất cũ → xem lại đề xuất mới, câu báo server giữ, phải xác nhận lại
  it('clears the resume confirmation when the proposal is stale', async () => {
    const { el, http, render, text } = await setup({ ...running, status: 'Paused', pausedSince: '2026-11-20' });
    const preview = { resumeOn: '2026-11-23', pausedDays: 3, newEndDate: '2026-11-29', remainingSessions: [{ date: '2026-11-24', name: 'Push' }], shifts: [] };

    (option(el, 'Tiếp tục').querySelector('input') as HTMLInputElement).click();
    await render();
    http.expectOne('/api/admin/phases/p2/resume-preview').flush(preview);
    await render();
    (el.querySelector('label.confirm input') as HTMLInputElement).click();
    await render();
    (el.querySelector('button.cta') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/resume' })
      .flush({ title: 'Đề xuất đã cũ.', code: 'phase.shift_stale' }, { status: 409, statusText: 'Conflict' });
    await render();
    http.expectOne('/api/admin/phases/p2/resume-preview').flush(preview);
    await render();

    expect(text('[role="alert"]')).toBe('Đề xuất đã cũ.');
    expect((el.querySelector('label.confirm input') as HTMLInputElement).checked).toBe(false);
    expect((el.querySelector('button.cta') as HTMLButtonElement).disabled).toBe(true);
  });

  it('disables extend until the server preview arrives and drops out-of-order previews', async () => {
    const { el, http, render } = await setup();

    (option(el, 'Gia hạn').querySelector('input') as HTMLInputElement).click();
    await render();
    const first = http.expectOne('/api/admin/phases/p2/extend-preview?weeks=1');
    expect((el.querySelector('button.cta') as HTMLButtonElement).disabled).toBe(true);
    first.flush({ newEndDate: '2026-12-03', shifts: [] });
    await render();
    expect((el.querySelector('button.cta') as HTMLButtonElement).disabled).toBe(false);
  });
});
