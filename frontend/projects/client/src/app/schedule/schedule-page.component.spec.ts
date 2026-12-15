import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MyDay, MyToday, MyWeek } from '../plan/my-plan.models';
import { SchedulePageComponent } from './schedule-page.component';
import { PHASE, PUSH } from './schedule.fixtures';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const TODAY = '/api/client/me/today';
const WEEK1 = '/api/client/me/phases/p1/weeks/1';
const MOVES = '/api/client/me/phases/p1/session-moves';

const today: MyToday = {
  today: '2026-11-30', greetingName: 'Quân', phase: PHASE, upcoming: null, week: null, session: null,
  targets: { steps: { kind: 'Range', from: 8000, to: 10000 }, sleep: null, water: { kind: 'Exact', from: 3, to: null }, salt: null },
  menu: null, nextSession: null,
  todos: { log: null, checkIn: false }, steps: { today: 0, min: 8000, remaining: 8000, percent: 0 },
};

const day = (date: string, over: Partial<MyDay> = {}): MyDay => ({ date, isToday: false, isPaused: false, sessions: [], targets: null, ...over });

const week: MyWeek = {
  phase: PHASE, number: 1, start: '2026-11-30', end: '2026-12-06',
  days: [
    day('2026-11-30', { isToday: true, sessions: [PUSH] }),
    day('2026-12-01', { sessions: [{ ...PUSH, name: 'Pull', date: '2026-12-01', origin: '2026-12-01', canMove: true, moveTargets: ['2026-12-02'] }] }),
    day('2026-12-02'), day('2026-12-03'), day('2026-12-04'), day('2026-12-05'), day('2026-12-06'),
  ],
};

describe('SchedulePageComponent', () => {
  async function setup(todayBody: MyToday = today, tuan?: string) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(SchedulePageComponent);
    if (tuan) fixture.componentRef.setInput('tuan', tuan);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(TODAY).flush(todayBody);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    return { fixture, http, el, render };
  }

  // prototype HvLich: tiêu đề, dòng phase, chip tuần, danh sách ngày, chi tiết buổi hôm nay
  it('renders the week like the prototype with today selected', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Lịch và giáo án');
    expect(el.querySelector('header p')?.textContent?.trim())
      .toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ.');
    const chips = [...el.querySelectorAll('[role="tab"]')].map((c) => c.textContent?.trim());
    expect(chips).toEqual(['Tuần 1 (30/11), hiện tại', 'Tuần 2 (07/12)', 'Tuần 3 (14/12)', 'Tuần 4 (21/12)']);
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 1 (30/11), hiện tại');
    const days = el.querySelectorAll('ol.days > li');
    expect(days.length).toBe(7);
    expect(days[0].textContent).toContain('T2');
    expect(days[0].textContent).toContain('Hôm nay');
    expect(days[2].textContent).toContain('Nghỉ, đi bộ đủ số bước');
    expect(el.querySelector('ol.days button[aria-pressed="true"]')?.textContent).toContain('Push');
    expect(el.querySelector('.when')?.textContent?.trim()).toBe('Thứ Hai 30/11, tuần 1');
    expect(el.querySelector('#h-buoi')?.textContent?.trim()).toBe('Push');
    expect(el.querySelector('.gear')?.textContent?.trim()).toBe('Ngực + Vai + Tay sau. Dụng cụ: Machine, Cable');
    const rows = el.querySelectorAll('ol.exercises > li');
    expect(rows.length).toBe(3);
    expect(rows[0].querySelector('a')?.textContent?.trim()).toBe('Video mẫu');
    expect(rows[1].querySelector('a')).toBeNull();
    expect(rows[0].textContent).toContain('Ngồi sát lưng ghế');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-016 @ADR-f11-hom-nay-lich-dinh-duong-005: chỉ các ngày server cho phép, kèm "Giữ nguyên"
  it('offers keep + the allowed days and moves the session', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    const select = el.querySelector('select#move-0') as HTMLSelectElement;
    expect([...select.options].map((o) => o.textContent?.trim())).toEqual(['Giữ nguyên', 'Thứ Tư 02/12 (đang nghỉ)', 'Thứ Sáu 04/12 (đang nghỉ)']);
    expect(el.querySelector('.move .note')?.textContent?.trim()).toBe('Nghỉ Thứ 4 và Chủ nhật.');

    select.value = '2026-12-02';
    select.dispatchEvent(new Event('change'));
    const req = http.expectOne(MOVES);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ from: '2026-11-30', to: '2026-12-02' });
    req.flush(null, { status: 204, statusText: 'No Content' });
    await render();

    const moved: MyWeek = {
      ...week,
      days: week.days.map((d) => d.date === '2026-11-30' ? { ...d, sessions: [] }
        : d.date === '2026-12-02' ? { ...d, sessions: [{ ...PUSH, date: '2026-12-02', moveTargets: ['2026-11-30', '2026-12-04'] }] } : d),
    };
    http.expectOne(WEEK1).flush(moved);
    await render();

    expect(el.querySelector('[role="status"]')?.textContent?.trim()).toBe('Đã dời Push sang Thứ Tư 02/12.');
    expect(el.querySelector('.when')?.textContent?.trim()).toBe('Thứ Tư 02/12, tuần 1');
    expect(el.querySelector('.moved')?.textContent?.trim()).toBe('Dời từ Thứ Hai 30/11');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-016: lỗi từ server hiện nguyên câu tiếng Việt, lựa chọn trở về "Giữ nguyên"
  it('shows the server message when the move is refused', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    const select = el.querySelector('select#move-0') as HTMLSelectElement;
    select.value = '2026-12-04';
    select.dispatchEvent(new Event('change'));
    http.expectOne(MOVES).flush({ title: 'Ngày này đã có buổi.', code: 'session_move.day_taken' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Ngày này đã có buổi.');
    expect((el.querySelector('select#move-0') as HTMLSelectElement).value).toBe('');
  });

  // prototype: ngày nghỉ "Ngày nghỉ. Đi bộ đủ …"; buổi không dời được (đã có nhật ký) → không có khối dời
  it('shows the rest-day text and hides the move block for a session that cannot move', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush({ ...week, days: [day('2026-11-30', { isToday: true, sessions: [{ ...PUSH, canMove: false, moveTargets: [] }] }),
      day('2026-12-02', { targets: today.targets })] });
    await render();
    expect(el.querySelector('select#move-0')).toBeNull();

    (el.querySelectorAll('ol.days button')[1] as HTMLButtonElement).click();
    await render();
    expect(el.querySelector('.when')?.textContent?.trim()).toBe('Thứ Tư 02/12, tuần 1');
    expect(el.querySelector('#h-buoi')?.textContent?.trim()).toBe('Ngày nghỉ');
    expect(el.querySelector('.rest')?.textContent?.trim())
      .toBe('Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập.');
  });

  // chip tuần khác → tải tuần đó; ?tuan=2 mở thẳng tuần 2
  it('loads another week from the chips and from ?tuan=', async () => {
    const { http, el, render } = await setup(today, '2');
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({ ...week, number: 2, start: '2026-12-07', end: '2026-12-13' });
    await render();
    (el.querySelectorAll('[role="tab"]')[2] as HTMLButtonElement).click();
    http.expectOne('/api/client/me/phases/p1/weeks/3').flush({ ...week, number: 3 });
    await render();
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 3 (14/12)');
  });

  // SA-02 (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te): phase kết thúc sớm — dòng phase theo ngày kết thúc thực tế, không chip
  // "hiện tại" dù hôm nay còn trong khoảng dự kiến
  it('shows the actual range of an early-ended phase without a current week', async () => {
    const ended = { ...PHASE, status: 'Ended' as const, endedOn: '2026-12-03', weekNumber: 1 };
    const { http, el, render } = await setup({ ...today, phase: ended });
    http.expectOne(WEEK1).flush({ ...week, phase: ended });
    await render();
    expect(el.querySelector('header p')?.textContent?.trim())
      .toBe('Phase 1: PPL + Upper, 30/11–03/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ.');
    const chips = [...el.querySelectorAll('[role="tab"]')].map((c) => c.textContent?.trim());
    expect(chips).toEqual(['Tuần 1 (30/11)', 'Tuần 2 (07/12)', 'Tuần 3 (14/12)', 'Tuần 4 (21/12)']);
  });

  // BUG-12 (docs/business-rules/changes/archived/2026-12-15-lich-tuan-ngoai-phase.md): ?tuan= ngoài phase → mở tuần mặc định, báo ngắn và
  // sửa URL về tuần đang xem; chọn tuần khác thì bỏ câu báo
  it('tells when ?tuan= is not a week of the phase and normalises the URL', async () => {
    const { http, el, render, fixture } = await setup(today, '5');
    http.expectNone('/api/client/me/phases/p1/weeks/5');
    http.expectOne(WEEK1).flush(week);
    await render();
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 1 (30/11), hiện tại');
    expect(el.querySelector('p.notice[role="status"]')?.textContent?.trim()).toBe('Phase này không có tuần 5. Đang xem tuần 1.');
    const router = fixture.debugElement.injector.get(Router);
    expect(router.url).toBe('/?tuan=1');
    (el.querySelectorAll('[role="tab"]')[1] as HTMLButtonElement).click();
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({ ...week, number: 2 });
    await render();
    expect(el.querySelector('p.notice')).toBeNull();
  });

  it('shows no notice for a valid ?tuan=', async () => {
    const { http, el, render } = await setup(today, '2');
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({ ...week, number: 2 });
    await render();
    expect(el.querySelector('p.notice')).toBeNull();
  });

  // ?tuan=02 là tuần 2 (so theo số, không theo chữ) → không báo
  it('shows no notice for a valid ?tuan= written with a leading zero', async () => {
    const { http, el, render } = await setup(today, '02');
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({ ...week, number: 2 });
    await render();
    expect(el.querySelector('p.notice')).toBeNull();
  });

  it('tells when ?tuan= is not a number', async () => {
    const { http, el, render } = await setup(today, 'abc');
    http.expectOne(WEEK1).flush(week);
    await render();
    expect(el.querySelector('p.notice[role="status"]')?.textContent?.trim()).toBe('Phase này không có tuần abc. Đang xem tuần 1.');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-002 @BR-f11-hom-nay-lich-dinh-duong-004 *(suy ra)*: chưa có phase / phase Đã lên lịch → không gọi API tuần
  it('shows the waiting text when there is no phase with content', async () => {
    const { http, el } = await setup({ ...today, phase: null });
    http.expectNone((r) => r.url.includes('/weeks/'));
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Coach đang chuẩn bị giáo án cho bạn.');
  });

  // server thật: phase Đã lên lịch → `phase: null` + `upcoming` (GetMyToday), không bao giờ phase.status 'Scheduled'
  it('tells when a scheduled phase starts', async () => {
    const { http, el } = await setup({ ...today, phase: null, upcoming: { name: 'Phase 1: PPL + Upper', startDate: '2026-12-08', waitsForCurrent: false } });
    http.expectNone((r) => r.url.includes('/weeks/'));
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Phase 1: PPL + Upper bắt đầu 08/12.');
  });

  it('tells a scheduled phase waits for the current one to end', async () => {
    const { http, el } = await setup({ ...today, phase: null, upcoming: { name: 'Phase 3', startDate: '2026-12-08', waitsForCurrent: true } });
    http.expectNone((r) => r.url.includes('/weeks/'));
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Phase 3 bắt đầu khi phase hiện tại kết thúc.');
  });

  // today() lỗi: chỉ báo lỗi tải, không kèm "Coach đang chuẩn bị…"
  it('shows only the load error when today fails', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: APP_CONFIG, useValue: { apiBaseUrl: '' } }, { provide: CLIENT_APP, useValue: 'client' }, provideRouter([]),
        provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SchedulePageComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(TODAY).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Không tải được lịch tập. Thử lại sau.');
    expect(el.querySelector('.empty')).toBeNull();
  });

  // chọn tuần 2 rồi tuần 3 liên tiếp: phản hồi tuần 2 về muộn không ghi đè tuần 3
  it('ignores a stale week response', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();
    const chips = el.querySelectorAll('[role="tab"]');
    (chips[1] as HTMLButtonElement).click();
    const w2 = http.expectOne('/api/client/me/phases/p1/weeks/2');
    (chips[2] as HTMLButtonElement).click();
    expect(w2.cancelled).toBe(true);
    http.expectOne('/api/client/me/phases/p1/weeks/3').flush({ ...week, number: 3 });
    await render();
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 3 (14/12)');
  });
  // @BR-f12-nhat-ky-checkin-043 *(suy ra)*: nhãn ngày theo nhật ký — "Đã tập" (--okBg/--okInk), "Lưu dở" (--warnBg/--warn), "Bỏ buổi" (--pausedBg);
  // chưa có nhật ký giữ nhãn F11
  it('labels days by their log status', async () => {
    const { http, el, render } = await setup({ ...today, today: '2026-12-03' });
    http.expectOne(WEEK1).flush({
      ...week,
      days: [
        day('2026-11-30', { sessions: [{ ...PUSH, logStatus: 'Completed' }] }),
        day('2026-12-01', { sessions: [{ ...PUSH, name: 'Pull', date: '2026-12-01', origin: '2026-12-01', logStatus: 'Draft' }] }),
        day('2026-12-02', { sessions: [{ ...PUSH, name: 'Legs', date: '2026-12-02', origin: '2026-12-02', logStatus: 'Skipped' }] }),
        day('2026-12-03', { isToday: true, sessions: [{ ...PUSH, name: 'Upper', date: '2026-12-03', origin: '2026-12-03' }] }),
        day('2026-12-04', { sessions: [{ ...PUSH, name: 'Arms', date: '2026-12-04', origin: '2026-12-04' }] }),
        day('2026-12-05'),
      ],
    });
    await render();

    const badges = [...el.querySelectorAll('ol.days .badge')];
    expect(badges.map((b) => b.textContent?.trim())).toEqual(['Đã tập', 'Lưu dở', 'Bỏ buổi', 'Hôm nay', 'Chưa tập', 'Nghỉ']);
    expect(badges.map((b) => [...b.classList].find((c) => c.startsWith('b-')))).toEqual(['b-done', 'b-draft', 'b-skipped', 'b-today', 'b-todo', 'b-rest']);
  });

  // tech-design §3 UI HvLich: "Mở nhật ký buổi" (link /nhat-ky/{ngày}) khi ngày ≤ hôm nay; ngày sau hôm nay không có
  it('links a session up to today to its log', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    const open = [...el.querySelectorAll<HTMLAnchorElement>('.detail a')].find((a) => a.textContent?.trim() === 'Mở nhật ký buổi');
    expect(open?.getAttribute('href')).toBe('/nhat-ky/2026-11-30');
    expect(open?.classList).toContain('open-log');

    (el.querySelectorAll('ol.days button')[1] as HTMLButtonElement).click();
    await render();
    expect(el.querySelector('#h-buoi')?.textContent?.trim()).toBe('Pull');
    expect(el.textContent).not.toContain('Mở nhật ký buổi');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-007 *(suy ra)*: backend trả ngày tạm dừng với isPaused=true và sessions rỗng — không hiện câu "Ngày nghỉ"
  it('shows a paused day as paused, not as a rest day', async () => {
    const { http, el, render } = await setup({ ...today, phase: { ...PHASE, status: 'Paused', pausedSince: '2026-12-02' } });
    http.expectOne(WEEK1).flush({ ...week, days: [day('2026-11-30', { isToday: true, sessions: [PUSH] }), day('2026-12-02', { isPaused: true })] });
    await render();
    (el.querySelectorAll('ol.days button')[1] as HTMLButtonElement).click();
    await render();
    expect(el.querySelectorAll('ol.days > li')[1].textContent).toContain('Tạm dừng');
    expect(el.querySelector('.when')?.textContent?.trim()).toBe('Thứ Tư 02/12, tuần 1');
    expect(el.querySelector('#h-buoi')?.textContent?.trim()).toBe('Phase tạm dừng');
    expect(el.querySelector('p.rest')).toBeNull();
  });

  // @BR-f14-chinh-hanh-vi-nho-009 @ADR-f14-chinh-hanh-vi-nho-004: tải tuần mới lỗi → báo lỗi, không còn lịch tuần cũ; chip đang chọn là tuần mới
  it('does not keep the previous week when the newly picked week fails to load', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();
    [...el.querySelectorAll<HTMLButtonElement>('[role="tab"]')][1].click();
    await render();
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({}, { status: 500, statusText: 'Error' });
    await render();
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Không tải được lịch tập. Thử lại sau.');
    expect(el.querySelectorAll('ol.days > li').length).toBe(0);
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 2 (07/12)');

    // bấm lại chip tuần vừa lỗi → thử tải lại
    [...el.querySelectorAll<HTMLButtonElement>('[role="tab"]')][1].click();
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({ ...week, number: 2, start: '2026-12-07', end: '2026-12-13' });
    await render();
    expect(el.querySelector('[role="alert"]')).toBeNull();
    expect(el.querySelectorAll('ol.days > li').length).toBe(7);
  });

  // @ADR-f14-chinh-hanh-vi-nho-004: phase đã kết thúc từ lâu → không chip nào là "hiện tại"
  it('marks no week as current for a long-ended phase', async () => {
    const ended = { ...PHASE, status: 'Ended' as const, weekNumber: null, endedOn: '2026-12-27' };
    const { http, el, render } = await setup({ ...today, today: '2027-03-01', phase: ended });
    http.expectOne('/api/client/me/phases/p1/weeks/4').flush({ ...week, phase: ended, number: 4, start: '2026-12-21', end: '2026-12-27' });
    await render();
    const chips = [...el.querySelectorAll('[role="tab"]')].map((c) => c.textContent?.trim());
    expect(chips).toEqual(['Tuần 1 (30/11)', 'Tuần 2 (07/12)', 'Tuần 3 (14/12)', 'Tuần 4 (21/12)']);
  });

  // @BR-f14-chinh-hanh-vi-nho-010: lời nhắc ngày nghỉ theo chỉ tiêu của chính ngày đó
  it('reminds rest-day targets of that day', async () => {
    const { http, el, render } = await setup();
    const restDay = day('2026-12-02', { targets: { steps: { kind: 'Range', from: 6000, to: 8000 }, sleep: null, water: null, salt: null } });
    http.expectOne(WEEK1).flush({ ...week, days: week.days.map((d) => (d.date === '2026-12-02' ? restDay : d)) });
    await render();
    [...el.querySelectorAll<HTMLButtonElement>('ol.days button')][2].click();
    await render();
    expect(el.querySelector('.rest')?.textContent?.trim()).toBe('Ngày nghỉ. Đi bộ đủ 6.000–8.000 bước, ăn theo thực đơn như ngày tập.');
  });

  // @BR-f14-chinh-hanh-vi-nho-005: phase quá hạn → chip tuần 5 "hiện tại" và mở sẵn tuần 5
  it('shows overdue week chips and opens the week of today', async () => {
    const overdue = { ...PHASE, weekNumber: null, weekStarts: [...PHASE.weekStarts, '2026-12-28'] };
    const { http, el, render } = await setup({ ...today, today: '2026-12-29', phase: overdue });
    http.expectOne('/api/client/me/phases/p1/weeks/5').flush({ ...week, phase: overdue, number: 5, start: '2026-12-28', end: '2027-01-03' });
    await render();
    expect([...el.querySelectorAll('[role="tab"]')].at(-1)?.textContent?.trim()).toBe('Tuần 5 (28/12), hiện tại');
  });
});
