import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PhaseEndPanelComponent } from './phase-end-panel.component';
import { EndPhaseResult, PhaseDetail, PhaseListItem } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const running: PhaseListItem = { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running' };
const result = (next: EndPhaseResult['next'] = null): EndPhaseResult => ({ phase: { id: 'p2', status: 'Ended' } as PhaseDetail, next });
const next = (startDate: string): PhaseListItem =>
  ({ id: 'p3', name: 'Phase 3', startDate, endDate: '2027-01-24', weeks: 8, status: 'Scheduled' });

describe('PhaseEndPanelComponent', () => {
  async function setup(nextPhase: PhaseListItem | null = null, today = '2026-12-10') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseEndPanelComponent);
    fixture.componentRef.setInput('phase', running);
    fixture.componentRef.setInput('next', nextPhase);
    fixture.componentRef.setInput('today', today);
    const ended: EndPhaseResult[] = [];
    let cancelled = 0;
    fixture.componentInstance.ended.subscribe((p) => ended.push(p));
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v1' });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const button = (label: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
    const lines = () => [...el.querySelectorAll('p.lead')].map((p) => p.textContent?.trim());
    const options = () => [...el.querySelectorAll('label.mode')].map((l) => ({
      title: l.querySelector('.m-title')?.textContent?.trim(),
      description: l.querySelector('.m-desc')?.textContent?.trim(),
      checked: (l.querySelector('input') as HTMLInputElement).checked,
    }));
    return { http, el, render, button, lines, options, ended, cancelled: () => cancelled };
  }

  // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-023: không phase kế tiếp → xác nhận +
  // ô lý do tuỳ chọn (để trống → reason null), nextStart null
  it('ends a running phase with the optional reason left empty', async () => {
    const { el, http, render, button, lines, ended } = await setup();

    const heading = el.querySelector('section h3')!;
    expect(heading.textContent?.trim()).toBe('Kết thúc Phase 2?');
    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe(heading.id);
    expect(lines()).toEqual(['Ngày kết thúc thực tế là hôm nay 10/12. Phase đã kết thúc không mở lại được.']);
    expect(el.querySelector('fieldset')).toBeNull();
    expect(el.querySelector('label.field .label')?.textContent?.trim()).toBe('Lý do kết thúc (không bắt buộc)');
    const area = el.querySelector('label.field textarea') as HTMLTextAreaElement;
    expect([area.getAttribute('maxlength'), area.getAttribute('rows'), area.value]).toEqual(['500', '3', '']);

    button('Kết thúc phase')!.click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' });
    expect(req.request.body).toEqual({ version: 'v1', nextStart: null, reason: null });
    req.flush(result());
    await render();

    expect(ended).toEqual([result()]);
  });

  // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do coach ghi được gửi (đã trim)
  it('sends the trimmed reason', async () => {
    const { el, http, render, button } = await setup();

    const area = el.querySelector('label.field textarea') as HTMLTextAreaElement;
    area.value = '  Học viên chấn thương vai  ';
    area.dispatchEvent(new Event('input'));
    await render();
    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: null, reason: 'Học viên chấn thương vai' });
  });

  // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-025: phase kế tiếp quá hẹn → chọn hôm nay (mặc định) hoặc giữ ngày hẹn
  it('lets the coach keep the booked start of an overdue next phase', async () => {
    const { el, http, render, button, lines, options } = await setup(next('2026-11-30'));

    expect(lines()).toEqual([
      'Ngày kết thúc thực tế là hôm nay 10/12. Phase đã kết thúc không mở lại được.',
      'Phase kế tiếp Phase 3 đã tới ngày hẹn 30/11.',
    ]);
    expect(options()).toEqual([
      { title: 'Bắt đầu hôm nay 10/12', description: 'Tuần 1 tính từ hôm nay.', checked: true },
      { title: 'Giữ ngày đã hẹn 30/11', description: 'Học viên vào thẳng tuần 2.', checked: false },
    ]);

    ([...el.querySelectorAll('label.mode input')][1] as HTMLInputElement).click();
    await render();
    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: 'scheduled', reason: null });
  });

  // PO chốt 2026-12-05: quá hẹn dưới 7 ngày → "vẫn ở tuần 1, đã qua n ngày"
  it('says how many days of week 1 have passed when the next phase is less than a week overdue', async () => {
    const { options } = await setup(next('2026-12-07'));

    expect(options()[1]).toEqual({ title: 'Giữ ngày đã hẹn 07/12', description: 'Học viên vẫn ở tuần 1, đã qua 3 ngày.', checked: false });
  });

  it('sends today by default for an overdue next phase', async () => {
    const { http, button } = await setup(next('2026-12-08'));

    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: 'today', reason: null });
  });

  // @BR-f06a-phat-hanh-vong-doi-024: hẹn đúng hôm nay → nêu phase kế tiếp, không có lựa chọn
  it('does not ask for a date when the next phase is booked for today', async () => {
    const { el, http, button, lines } = await setup(next('2026-12-10'));

    expect(lines()[1]).toBe('Phase kế tiếp Phase 3 đã tới ngày hẹn 10/12.');
    expect(el.querySelector('fieldset')).toBeNull();
    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: null, reason: null });
  });

  // @ADR-f06a-phat-hanh-vong-doi-010: server từ chối (vd. phase vừa được kết thúc ở nơi khác) → câu báo trong panel, không phát sự kiện
  it('shows a server error inside the panel', async () => {
    const { el, http, render, button, ended } = await setup(next('2026-12-08'));

    button('Kết thúc phase')!.click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).flush(
      { code: 'phase.end_not_running', title: 'Chỉ kết thúc được phase đang chạy.' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();

    expect(el.querySelector('section [role="alert"]')?.textContent?.trim()).toBe('Chỉ kết thúc được phase đang chạy.');
    expect(ended).toEqual([]);
    expect(button('Kết thúc phase')?.disabled).toBe(false);
  });

  // Final review M1: 409 → nạp lại version, câu báo của server giữ nguyên, bấm lại dùng version mới
  it('reloads the version after a 409 so the retry sends the fresh one', async () => {
    const { el, http, render, button, ended } = await setup();

    button('Kết thúc phase')!.click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).flush(
      { code: 'phase.version_conflict', title: 'Phase vừa đổi ở nơi khác. Tải lại rồi thử lại.' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v2' });
    await render();

    expect(el.querySelector('section [role="alert"]')?.textContent?.trim()).toBe('Phase vừa đổi ở nơi khác. Tải lại rồi thử lại.');
    button('Kết thúc phase')!.click();
    const retry = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' });
    expect(retry.request.body.version).toBe('v2');
    retry.flush(result());
    await render();
    expect(ended).toHaveLength(1);
  });

  it('emits cancelled on Huỷ', async () => {
    const { button, cancelled } = await setup();

    button('Huỷ')!.click();

    expect(cancelled()).toBe(1);
  });
});
