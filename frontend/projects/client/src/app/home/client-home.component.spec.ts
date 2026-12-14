import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MySession, MyToday } from '../plan/my-plan.models';
import { ClientHomeComponent } from './client-home.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const TODAY = '/api/client/me/today';

const push: MySession = {
  name: 'Push', date: '2026-11-30', origin: '2026-11-30', type: null, muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null,
  exercises: ['Incline Chest Press', 'Chest Press', '45° Incline Chest Fly', 'Lateral Raise'].map((name) => ({
    name, muscleGroup: 'Ngực', equipment: 'Máy', videoUrl: null, sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9', restSeconds: 120, note: null,
  })),
  canMove: false, moveTargets: [], logStatus: null,
};

const days = ['2026-11-30', '2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04', '2026-12-05', '2026-12-06'];
const names = ['Push', 'Pull', null, 'Legs', null, 'Upper', null];

const running: MyToday = {
  today: '2026-11-30', greetingName: 'Quân',
  phase: {
    id: 'p1', name: 'Phase 1: PPL + Upper', status: 'Running', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
    goal: 'Recomp', scheduleNote: 'Nghỉ Thứ 4 và Chủ nhật.', pausedSince: null, endedOn: null, weekNumber: 1,
    weekStarts: ['2026-11-30', '2026-12-07', '2026-12-14', '2026-12-21'],
  },
  upcoming: null,
  week: { number: 1, start: '2026-11-30', end: '2026-12-06', days: days.map((date, i) => ({ date, sessionName: names[i], isToday: i === 0, isPaused: false, logStatus: null })) },
  session: push,
  targets: { steps: { kind: 'Range', from: 8000, to: 10000 }, sleep: null, water: { kind: 'Exact', from: 3, to: null }, salt: { kind: 'Exact', from: 5, to: null } },
  menu: { kcal: 2204, protein: 166 },
  nextSession: { name: 'Pull', date: '2026-12-01' },
  todos: { log: { sessionName: 'Push', date: '2026-11-30', status: 'NotStarted', logged: 0, total: 7 }, checkIn: true },
  steps: { today: 3150, min: 8000, remaining: 4850, percent: 39 },
};

const empty: MyToday = {
  ...running, phase: null, upcoming: null, week: null, session: null, targets: null, menu: null, nextSession: null,
  todos: { log: null, checkIn: true }, steps: { today: 0, min: null, remaining: null, percent: null },
};

describe('ClientHomeComponent', () => {
  async function setup(today: MyToday) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientHomeComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(TODAY).flush(today);
    await settle();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const text = (selector: string) => el.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
    // Angular bỏ khoảng trắng giữa các span — ghép các span lá bằng dấu cách để so chuỗi hiển thị
    const spans = (selector: string) =>
      [...(el.querySelector(selector)?.querySelectorAll('span.small, span.strong') ?? [])].map((x) => x.textContent?.trim()).join(' ');
    return { el, text, spans };
  }

  // @ADR-f11-hom-nay-lich-dinh-duong-009: prototype HvHomNay: "Thứ Hai, 30/11", "Chào Quân, hôm nay tập Push", "Phase 1: PPL + Upper, tuần 1/4 (30/11–06/12)",
  // dải 7 ngày, thẻ buổi hôm nay, lời dặn, buổi kế tiếp "Pull, thứ ba 01/12"
  it('renders today like the prototype', async () => {
    const { el, text, spans } = await setup(running);

    expect(text('.date')).toBe('Thứ Hai, 30/11');
    expect(text('h1')).toBe('Chào Quân, hôm nay tập Push');
    expect(text('.phase-line')).toBe('Phase 1: PPL + Upper, tuần 1/4 (30/11–06/12)');
    expect(text('#h-lt')).toBe('Lịch tuần 1');
    const strip = [...el.querySelectorAll('.strip li')].map((li) => [...li.querySelectorAll('span')].map((s) => s.textContent?.trim()).filter(Boolean).join(' '));
    expect(strip).toEqual(['T2 30 Push', 'T3 01 Pull', 'T4 02 Nghỉ', 'T5 03 Legs', 'T6 04 Nghỉ', 'T7 05 Upper', 'CN 06 Nghỉ']);
    expect(el.querySelector('.strip li.today')?.textContent).toContain('30');
    expect(text('.hero .count')).toBe('Buổi hôm nay, 4 bài');
    expect(text('.hero .name')).toBe('Push: Ngực + Vai + Tay sau');
    expect(text('.hero .desc')).toBe('Mở đầu bằng Incline Chest Press, Chest Press, 45° Incline Chest Fly. Ghi tạ và reps từng set ngay sau mỗi bài.');
    expect(text('.coach-note .label')).toBe('Lời dặn của coach cho Phase 1: PPL + Upper');
    expect(text('.coach-note .body')).toBe('Nghỉ Thứ 4 và Chủ nhật.');
    // F12: bước chân thành thẻ riêng (thẻ .steps); nước/muối F11 giữ nguyên
    const targets = [...el.querySelectorAll('.target')].map((t) => [...t.querySelectorAll('span')].map((s) => s.textContent?.trim()).join(' '));
    expect(targets).toEqual(['Nước hôm nay Chỉ tiêu 3 lít', 'Muối hôm nay Chỉ tiêu 5 g']);
    expect(spans('.menu')).toBe('Thực đơn mỗi ngày 2.204 kcal, protein 166 g');
    expect(spans('.next')).toBe('Buổi kế tiếp Pull, thứ ba 01/12');
  });

  // @BR-f12-nhat-ky-checkin-040 @BR-f12-nhat-ky-checkin-041: prototype HvHomNay cột phải "Việc còn thiếu" (thay "Chỉ tiêu hôm nay" của F11)
  it('lists the missing log and check-in like the prototype', async () => {
    const { el, text } = await setup(running);

    expect(text('.aside h2')).toBe('Việc còn thiếu');
    const todos = [...el.querySelectorAll<HTMLAnchorElement>('a.todo')];
    expect(todos.map((a) => [...a.querySelectorAll('.strong, .small')].map((s) => s.textContent?.trim()).join(' | '))).toEqual([
      'Nhật ký buổi Push | Chưa ghi 0/7 bài. Ghi sau khi tập xong.',
      'Check-in hôm nay | Cân nặng lúc vừa thức dậy, bước chân, giấc ngủ',
    ]);
    expect(todos[0].getAttribute('href')).toBe('/nhat-ky/2026-11-30');
    expect(todos[0].querySelector('.todo-dot')?.classList).toContain('warn');
    expect(todos[1].getAttribute('href')).toBe('/check-in');
    expect(todos[1].querySelector('.todo-dot')?.classList).toContain('primary');
    expect(el.textContent).not.toContain('Đã xong việc hôm nay.');
  });

  // @BR-f12-nhat-ky-checkin-040: nhật ký Lưu dở *(suy ra)* "Lưu dở, 3/7 bài."; không còn việc *(suy ra)* "Đã xong việc hôm nay."
  it('shows a draft log and the all-done line', async () => {
    const draft = await setup({
      ...running, session: { ...push, logStatus: 'Draft' }, todos: { log: { ...running.todos.log!, status: 'Draft', logged: 3 }, checkIn: false },
    });
    expect([...draft.el.querySelectorAll('a.todo .small')].map((s) => s.textContent?.trim())).toEqual(['Lưu dở, 3/7 bài.']);
    expect(draft.text('.hero .cta')).toBe('Ghi tiếp buổi tập');
    TestBed.resetTestingModule();

    const done = await setup({ ...running, session: { ...push, logStatus: 'Completed' }, todos: { log: null, checkIn: false } });
    expect(done.el.querySelectorAll('a.todo').length).toBe(0);
    expect(done.text('.all-done')).toBe('Đã xong việc hôm nay.');
    expect(done.text('.hero .cta')).toBe('Xem nhật ký buổi');
  });

  // @BR-f14-chinh-hanh-vi-nho-022: buổi Hoàn thành/Bỏ buổi không còn câu hướng dẫn ghi set
  it.each(['Completed', 'Skipped'] as const)('drops the logging hint for a %s session', async (status) => {
    const { el } = await setup({ ...running, session: { ...push, logStatus: status } });
    expect(el.querySelector('.hero .desc')?.textContent ?? '').not.toContain('Ghi tạ và reps từng set ngay sau mỗi bài.');
  });

  // @BR-f14-chinh-hanh-vi-nho-022
  it('keeps the logging hint for a draft session', async () => {
    const { el } = await setup({ ...running, session: { ...push, logStatus: 'Draft' } });
    expect(el.querySelector('.hero .desc')?.textContent).toContain('Ghi tạ và reps từng set ngay sau mỗi bài.');
  });

  // @BR-f12-nhat-ky-checkin-042: prototype thẻ "Bước chân hôm nay": 3.150, "bước, còn 4.850", thanh "Đạt 39% chỉ tiêu tối thiểu"
  it('shows today steps with progress like the prototype', async () => {
    const { el, text } = await setup(running);

    expect(text('.steps .s-title')).toBe('Bước chân hôm nay');
    expect(text('.steps .s-target')).toBe('Chỉ tiêu 8.000–10.000');
    expect(text('.steps .s-num')).toBe('3.150');
    expect(text('.steps .s-rest')).toBe('bước, còn 4.850');
    const bar = el.querySelector<HTMLElement>('.steps [role="img"]');
    expect(bar?.getAttribute('aria-label')).toBe('Đạt 39% chỉ tiêu tối thiểu');
    expect(bar?.querySelector<HTMLElement>('.s-fill')?.style.width).toBe('39%');
  });

  // @BR-f12-nhat-ky-checkin-042: không có chỉ tiêu bước → không thanh, không "còn"
  it('shows steps without progress when there is no steps target', async () => {
    const { el, text } = await setup({
      ...running, targets: { ...running.targets!, steps: null }, steps: { today: 3150, min: null, remaining: null, percent: null },
    });

    expect(text('.steps .s-num')).toBe('3.150');
    expect(text('.steps .s-rest')).toBe('bước');
    expect(el.querySelector('.steps .s-target')).toBeNull();
    expect(el.querySelector('.steps [role="img"]')).toBeNull();
  });

  // tech-design §3 UI HvHomNay: thẻ "Buổi hôm nay" là link /nhat-ky/{hôm nay} có "Bắt đầu ghi buổi tập"
  it('links the today session card to its log', async () => {
    const { el, text } = await setup(running);

    const hero = el.querySelector<HTMLAnchorElement>('a.hero');
    expect(hero?.getAttribute('href')).toBe('/nhat-ky/2026-11-30');
    expect(text('.hero .cta')).toBe('Bắt đầu ghi buổi tập');
  });

  // @BR-f12-nhat-ky-checkin-043: dải tuần chấm --ok (Hoàn thành) / --warn (Lưu dở), còn lại không chấm
  it('marks logged days on the week strip', async () => {
    const statuses = ['Completed', 'Draft', null, 'Skipped', null, null, null] as const;
    const { el } = await setup({
      ...running, week: { ...running.week!, days: running.week!.days.map((d, i) => ({ ...d, logStatus: statuses[i] })) },
    });

    const dots = [...el.querySelectorAll('.strip .dot')].map((d) => [...d.classList].filter((c) => c !== 'dot').join(' '));
    expect(dots).toEqual(['done', 'draft', '', '', '', '', '']);
  });

  it('says rest day when today has no session', async () => {
    const { el, text } = await setup({ ...running, session: null });

    expect(text('h1')).toBe('Chào Quân, hôm nay nghỉ');
    expect(el.querySelector('.hero')).toBeNull();
  });

  // @ADR-f11-hom-nay-lich-dinh-duong-009: tech-design §3 UI (suy ra): chưa có phase, đã lên lịch, chờ phase hiện tại, tạm dừng, đã kết thúc, quá ngày kết thúc dự kiến
  it('explains every phase state', async () => {
    expect((await setup(empty)).text('.state')).toBe('Coach đang chuẩn bị giáo án cho bạn.');
    TestBed.resetTestingModule();

    // Backend thật: phase Đã lên lịch → phase null + upcoming; chỉ đúng một thông báo
    const scheduled = await setup({ ...empty, upcoming: { name: 'Phase 3', startDate: '2026-12-08', waitsForCurrent: false } });
    expect(scheduled.text('.upcoming')).toBe('Phase 3 bắt đầu 08/12.');
    expect(scheduled.el.querySelector('.state')).toBeNull();
    expect(scheduled.text('h1')).toBe('Chào Quân');
    TestBed.resetTestingModule();

    const scheduledWaits = await setup({ ...empty, upcoming: { name: 'Phase 3', startDate: '2026-11-30', waitsForCurrent: true } });
    expect(scheduledWaits.text('.upcoming')).toBe('Phase 3 bắt đầu khi phase hiện tại kết thúc.');
    expect(scheduledWaits.el.querySelector('.state')).toBeNull();
    TestBed.resetTestingModule();

    const waiting = await setup({ ...running, upcoming: { name: 'Phase 2', startDate: '2026-11-30', waitsForCurrent: true } });
    expect(waiting.text('.upcoming')).toBe('Phase 2 bắt đầu khi phase hiện tại kết thúc.');
    TestBed.resetTestingModule();

    const later = await setup({ ...running, upcoming: { name: 'Phase 2', startDate: '2026-12-28', waitsForCurrent: false } });
    expect(later.text('.upcoming')).toBe('Phase 2 bắt đầu 28/12.');
    TestBed.resetTestingModule();

    const paused = await setup({ ...running, phase: { ...running.phase!, status: 'Paused', pausedSince: '2026-11-30' }, session: null, nextSession: null });
    expect(paused.text('.state')).toBe('Phase 1: PPL + Upper đang tạm dừng từ 30/11.');
    expect(paused.text('h1')).toBe('Chào Quân');
    TestBed.resetTestingModule();

    const ended = await setup({ ...running, phase: { ...running.phase!, status: 'Ended', endedOn: '2026-11-29', weekNumber: null }, week: null, session: null, nextSession: null });
    expect(ended.text('.state')).toBe('Phase 1: PPL + Upper đã kết thúc ngày 29/11.');
    TestBed.resetTestingModule();

    const overdue = await setup({ ...running, today: '2026-12-28', phase: { ...running.phase!, weekNumber: null } });
    expect(overdue.text('.phase-line')).toBe('Phase 1: PPL + Upper, đã qua ngày kết thúc dự kiến 27/12');
  });

  it('reports a load failure', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientHomeComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(TODAY).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('Không tải được trang hôm nay');
  });
});
