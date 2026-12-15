import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Observable, Subject, of, throwError } from 'rxjs';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { MyTrackingApi } from '../tracking/my-tracking.api';
import { MyLogExercise, MySessionLog, MySessionLogSummary } from '../tracking/my-tracking.models';
import { SessionLogPageComponent } from './session-log-page.component';

const DATE = '2026-11-22';
const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

const ex = (slot: number, name: string, over: Partial<MyLogExercise> = {}): MyLogExercise => ({
  slot, exerciseId: `e${slot}`, name, videoUrl: null, plannedSets: 3, plannedReps: '8-10', plannedRir: '1-2', restSeconds: 120, coachNote: null,
  actualRir: null, note: null, sets: [], volume: 0, previous: null, ...over,
});

/** Dữ liệu mẫu theo prototype HvNhatKy: Push 5 bài, 3 bài có set, bài 4 Pec deck đang ghi. */
const LOG: MySessionLog = {
  date: DATE, origin: DATE, phaseId: 'p1', phaseName: 'Phase 1', weekNumber: 2, sessionName: 'Push', status: 'Draft',
  progress: { logged: 3, total: 5 }, savedAt: '2026-11-22T14:47:00+00:00', canEdit: true, blockedCode: null,
  exercises: [
    ex(1, 'Incline dumbbell press', { actualRir: '1', volume: 650, sets: [{ number: 1, kg: 26, reps: 9 }, { number: 2, kg: 26, reps: 8 }, { number: 3, kg: 26, reps: 8 }] }),
    ex(2, 'Machine shoulder press', { actualRir: '1', volume: 1320, sets: [{ number: 1, kg: 40, reps: 12 }, { number: 2, kg: 40, reps: 11 }, { number: 3, kg: 40, reps: 10 }] }),
    ex(3, 'Cable lateral raise', { actualRir: '0', volume: 315, sets: [{ number: 1, kg: 7.5, reps: 15 }, { number: 2, kg: 7.5, reps: 14 }, { number: 3, kg: 7.5, reps: 13 }] }),
    ex(4, 'Pec deck', {
      plannedSets: 2, plannedReps: '12-15', plannedRir: '0-1', restSeconds: 90, videoUrl: 'https://video.example/pec-deck',
      coachNote: 'giữ ngực mở, dừng 1 giây ở điểm co.', previous: { date: '2026-11-15', sets: [{ kg: 55, reps: 14 }, { kg: 55, reps: 13 }] },
    }),
    ex(5, 'Overhead cable triceps extension', { plannedSets: 3, plannedReps: '10-12', plannedRir: '1-2' }),
  ],
};

const SUMMARY: MySessionLogSummary = { status: 'Draft', progress: { logged: 4, total: 5 }, savedAt: '2026-11-22T14:52:00+00:00', exerciseVolume: 825 };

/** API giả; RIR/ghi chú đã lưu có trong lần tải lại sau (như máy chủ). */
function fakeApi(log: MySessionLog | Observable<never> = LOG) {
  const state = log instanceof Observable ? null : structuredClone(log);
  return {
    sessionLog: vi.fn(() => (state ? of(structuredClone(state)) : (log as Observable<never>))),
    saveSet: vi.fn(() => of(SUMMARY)),
    deleteSet: vi.fn(() => of(SUMMARY)),
    saveExercise: vi.fn((_date: string, slot: number, body: { actualRir: string | null; note: string | null }) => {
      const e = state?.exercises.find((x) => x.slot === slot);
      if (e) Object.assign(e, { actualRir: body.actualRir, note: body.note });
      return of(SUMMARY);
    }),
    setStatus: vi.fn(() => of(SUMMARY)),
  };
}

describe('SessionLogPageComponent', () => {
  const innerWidth = window.innerWidth;
  afterEach(() => Object.defineProperty(window, 'innerWidth', { value: innerWidth, configurable: true }));

  async function setup(api = fakeApi(), width = 1280) {
    Object.defineProperty(window, 'innerWidth', { value: width, configurable: true });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ ngay: DATE }) } } },
        { provide: MyTrackingApi, useValue: api },
      ],
    });
    const fixture = TestBed.createComponent(SessionLogPageComponent);
    fixture.detectChanges();
    await settle();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const button = (text: string) =>
      [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.trim() === text) ?? null;
    const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    return { fixture, api, el, render, button, type };
  }

  // prototype HvNhatKy: header tên buổi, ngày + tuần, nhãn trạng thái
  it('renders the header like the prototype', async () => {
    const { el, api } = await setup();
    expect(api.sessionLog).toHaveBeenCalledWith(DATE);
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Push');
    expect(el.querySelector('header p')?.textContent?.trim()).toBe('Chủ nhật 22/11, tuần 2');
    const badge = el.querySelector('header .badge');
    expect(badge?.textContent?.trim()).toBe('Lưu dở, 3/5 bài');
    expect(badge?.classList).toContain('badge--draft');
  });

  it('lists exercises with tick, logged summary and volume, or the planned dose', async () => {
    const { el } = await setup();
    const items = el.querySelectorAll('ol[aria-label="Bài trong buổi"] > li');
    expect(items.length).toBe(5);
    expect(items[0].querySelector('.mark--done svg')).not.toBeNull();
    expect(items[0].querySelector('.item-name')?.textContent?.trim()).toBe('Incline dumbbell press');
    expect(items[0].querySelector('.item-sets')?.textContent?.trim()).toBe('26 kg × 9, 8, 8 (RIR 1)');
    expect(items[0].querySelector('.item-vol')?.textContent?.trim()).toBe('650 kg');
    expect(items[1].querySelector('.item-vol')?.textContent?.trim()).toBe('1.320 kg');
    expect(items[2].querySelector('.item-sets')?.textContent?.trim()).toBe('7,5 kg × 15, 14, 13 (RIR 0)');
    expect(items[3].querySelector('.item-sets')?.textContent?.trim()).toBe('2 × 12–15, RIR 0–1');
    expect(items[3].querySelector('.item-vol')?.textContent?.trim()).toBe('Đang ghi');
    expect(items[3].querySelector('.item--now')).not.toBeNull();
    expect(items[4].querySelector('.item-sets')?.textContent?.trim()).toBe('3 × 10–12, RIR 1–2');
    expect(items[4].querySelector('.mark--done')).toBeNull();
  });

  it('opens the first exercise without sets as the current block', async () => {
    const { el } = await setup();
    const block = el.querySelector('section[aria-label="Bài đang ghi"]')!;
    expect(block.querySelector('.current-index')?.textContent?.trim()).toBe('Bài 4/5');
    expect(block.querySelector('h2')?.textContent?.trim()).toBe('Pec deck');
    expect(block.querySelector<HTMLAnchorElement>('a.video')?.href).toBe('https://video.example/pec-deck');
    expect(block.querySelector('a.video')?.textContent?.trim()).toBe('Video mẫu');
    const dose = [...block.querySelectorAll('dl > div')].map((d) => [d.querySelector('dt')?.textContent?.trim(), d.querySelector('dd')?.textContent?.trim()]);
    expect(dose).toEqual([['Sets', '2'], ['Reps', '12–15'], ['RIR', '0–1'], ['Nghỉ', '90s']]);
    expect(block.querySelector('.coach')?.textContent?.trim())
      .toBe('Ghi chú coach: giữ ngực mở, dừng 1 giây ở điểm co. Lần trước (15/11): 55 kg × 14, 55 kg × 13.');
    const table = block.querySelector('[role="table"]')!;
    expect(table.getAttribute('aria-label')).toBe('Các set Pec deck');
    const rows = table.querySelectorAll('[role="row"]');
    expect(rows.length).toBe(3);
    expect([...rows[0].querySelectorAll('[role="columnheader"]')].map((c) => c.textContent?.trim())).toEqual(['Set', 'kg', 'Reps', 'Xong']);
    const kg = rows[1].querySelector<HTMLInputElement>('input[inputmode="decimal"]')!;
    const reps = rows[1].querySelector<HTMLInputElement>('input[inputmode="numeric"]')!;
    expect(kg.placeholder).toBe('55');
    expect(reps.placeholder).toBe('12–15');
    expect(rows[1].querySelector('button')?.getAttribute('aria-label')).toBe('Đánh dấu set 1 xong');
    expect(rows[1].querySelector('button')?.getAttribute('aria-pressed')).toBe('false');
    expect(block.querySelector('[role="radiogroup"]')?.getAttribute('aria-labelledby')).toBe('rirlbl');
    expect([...block.querySelectorAll('[role="radio"]')].map((r) => r.textContent?.trim())).toEqual(['0', '1', '2', '3', '4+']);
    expect(block.querySelector('label[for="note"]')?.textContent?.trim()).toBe('Ghi chú');
    expect(block.querySelector<HTMLTextAreaElement>('textarea#note')?.placeholder).toBe('Cảm giác, đau mỏi, thay máy…');
  });

  // @ADR-f12-nhat-ky-checkin-009: "Xong" lưu một set lên máy chủ; dòng trạng thái theo giờ lưu
  it('saves a set when "Xong" is pressed and shows the server time', async () => {
    const { el, api, render, type } = await setup();
    expect(el.querySelector('p[role="status"]')?.textContent?.trim()).toBe('Đã lưu lên máy chủ lúc 21:47. Mở máy khác vẫn thấy dữ liệu này.');
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="decimal"]')!, '55');
    type(row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    row.querySelector<HTMLButtonElement>('button[aria-label="Đánh dấu set 1 xong"]')!.click();
    await render();
    expect(api.saveSet).toHaveBeenCalledWith(DATE, 4, 1, { kg: 55, reps: 15 });
    expect(el.querySelector('p[role="status"]')?.textContent?.trim()).toBe('Đã lưu lên máy chủ lúc 21:52. Mở máy khác vẫn thấy dữ liệu này.');
  });

  // @ADR-f12-nhat-ky-checkin-009: bỏ "Xong" của set đã lưu = xoá set
  it('deletes a saved set when its "Xong" is pressed again', async () => {
    const withSet = structuredClone(LOG);
    withSet.exercises[3].sets = [{ number: 1, kg: 55, reps: 15 }];
    withSet.exercises[4].sets = [{ number: 1, kg: 20, reps: 12 }];
    const api = fakeApi(withSet);
    const { el, fixture, render } = await setup(api);
    fixture.componentInstance.current.set(4);
    await render();
    const done = el.querySelector<HTMLButtonElement>('button[aria-label="Đánh dấu set 1 xong"]')!;
    expect(done.getAttribute('aria-pressed')).toBe('true');
    done.click();
    await render();
    expect(api.deleteSet).toHaveBeenCalledWith(DATE, 4, 1);
    expect(api.saveSet).not.toHaveBeenCalled();
  });

  // @ADR-f12-nhat-ky-checkin-009: rời ô reps có giá trị → lưu set; trống → không gọi
  it('saves on leaving a filled reps cell only', async () => {
    const { el, api, type } = await setup();
    const row = el.querySelectorAll('[role="table"] [role="row"]')[2];
    const reps = row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!;
    reps.dispatchEvent(new Event('blur'));
    expect(api.saveSet).not.toHaveBeenCalled();
    type(row.querySelector<HTMLInputElement>('input[inputmode="decimal"]')!, '52,5');
    type(reps, '12');
    reps.dispatchEvent(new Event('blur'));
    expect(api.saveSet).toHaveBeenCalledWith(DATE, 4, 2, { kg: 52.5, reps: 12 });
  });

  it('saves actual RIR and the exercise note', async () => {
    const { el, api, render, type } = await setup();
    const one = [...el.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((r) => r.textContent?.trim() === '1')!;
    one.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledWith(DATE, 4, { actualRir: '1', note: null });
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, ' Đổi máy ');
    note.dispatchEvent(new Event('blur'));
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: '1', note: 'Đổi máy' });
  });

  // review: API ghi đè cả RIR và ghi chú, nên mỗi lần gửi phải mang giá trị mới nhất của cả hai
  it('keeps the newest note when RIR is picked after typing a note', async () => {
    const { el, api, render, type } = await setup();
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    [...el.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((r) => r.textContent?.trim() === '2')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: '2', note: 'Đau vai' });
  });

  it('keeps the newest RIR when the note is saved after picking RIR', async () => {
    const { el, api, render, type } = await setup();
    [...el.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((r) => r.textContent?.trim() === '3')!.click();
    await render();
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Ổn');
    note.dispatchEvent(new Event('blur'));
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: '3', note: 'Ổn' });
  });

  it('parses the kg cell: decimal point, decimal comma, thousands dots, invalid', async () => {
    const { el, api, render, type, fixture } = await setup();
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    const kg = row.querySelector<HTMLInputElement>('input[inputmode="decimal"]')!;
    const reps = row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!;
    for (const [text, expected] of [['22.5', 22.5], ['1.320', 1320], ['22,5', 22.5]] as const) {
      type(reps, '10');
      type(kg, text);
      reps.dispatchEvent(new Event('blur'));
      expect(api.saveSet).toHaveBeenLastCalledWith(DATE, 4, 1, { kg: expected, reps: 10 });
    }
    api.saveSet.mockClear();
    type(reps, '10');
    type(kg, 'abc');
    reps.dispatchEvent(new Event('blur'));
    await render();
    fixture.detectChanges();
    expect(api.saveSet).not.toHaveBeenCalled();
    expect(el.querySelector('p[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Số không hợp lệ.');
  });

  it('does not report a failed save when only the reload after a successful write fails', async () => {
    const api = fakeApi();
    const { el, render, type, fixture } = await setup(api);
    api.sessionLog.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    row.querySelector<HTMLButtonElement>('button')!.click();
    await render();
    fixture.detectChanges();
    expect(el.querySelector('p[role="alert"]')?.textContent).not.toContain('Chưa lưu được');
  });

  // review: lần tải lại sau set 1 về muộn hơn lần tải lại sau set 2 thì bị bỏ, không xoá set 2
  it('ignores a stale reload that lands after a newer one', async () => {
    const api = fakeApi();
    const { el, render, type, fixture } = await setup(api);
    const first = new Subject<MySessionLog>();
    const second = new Subject<MySessionLog>();
    api.sessionLog.mockReturnValueOnce(first as never).mockReturnValueOnce(second as never);
    const rows = () => el.querySelectorAll('[role="table"] [role="row"]');
    type(rows()[1].querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    rows()[1].querySelector<HTMLButtonElement>('button')!.click();
    type(rows()[2].querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '14');
    rows()[2].querySelector<HTMLButtonElement>('button')!.click();
    expect(api.saveSet).toHaveBeenCalledTimes(2);
    const withSets = (sets: { number: number; kg: number | null; reps: number }[]) => {
      const log = structuredClone(LOG);
      log.exercises[3].sets = sets;
      return log;
    };
    second.next(withSets([{ number: 1, kg: null, reps: 15 }, { number: 2, kg: null, reps: 14 }]));
    first.next(withSets([{ number: 1, kg: null, reps: 15 }]));
    await render();
    fixture.detectChanges();
    expect(rows()[2].querySelector('button')?.getAttribute('aria-pressed')).toBe('true');
    expect(rows()[2].querySelector<HTMLInputElement>('input[inputmode="numeric"]')!.value).toBe('14');
  });

  // review: ghi chú lưu hỏng thì rời ô lần sau gửi lại (chữ vẫn giữ trong ô)
  it('resends a note whose save failed on the next blur', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type, fixture } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    fixture.detectChanges();
    const again = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    expect(again.value).toBe('Đau vai');
    again.dispatchEvent(new Event('blur'));
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: null, note: 'Đau vai' });
  });

  // @BR-f14-chinh-hanh-vi-nho-001 @ADR-f14-chinh-hanh-vi-nho-006: ghi chú lưu lỗi → gửi lại khi lưu set kế tiếp thành công
  it('resends an unsaved note after the next successful write', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    row.querySelector<HTMLButtonElement>('button[aria-label="Đánh dấu set 1 xong"]')!.click();
    await render();
    expect(api.saveSet).toHaveBeenCalledTimes(1);
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: null, note: 'Đau vai' });
  });

  // @BR-f14-chinh-hanh-vi-nho-001: lần ghi kế tiếp cũng lỗi → không gửi lại; lần thành công sau mới gửi
  it('waits for a successful write before resending', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    api.setStatus.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type, button } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    button('Lưu dở')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(1);
    button('Lưu dở')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
  });

  // @BR-f14-chinh-hanh-vi-nho-001: lệnh RIR mang ghi chú thành công → không gửi lại thêm lần nào (không đè RIR mới)
  it('does not resend over a newer RIR that already carried the note', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type, button } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    button('2')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: '2', note: 'Đau vai' });
  });

  const offline = () => throwError(() => new HttpErrorResponse({ status: 0 })) as never;
  const pick = (el: HTMLElement, slot: number) => el.querySelectorAll<HTMLButtonElement>('ol[aria-label="Bài trong buổi"] button')[slot - 1].click();

  // @BR-f14-chinh-hanh-vi-nho-001 ví dụ 2: ghi chú của hai bài cùng lưu lỗi → lần ghi kế tiếp thành công gửi lại cả hai
  it('resends the unsaved notes of two exercises after the next successful write', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(offline()).mockReturnValueOnce(offline());
    const { el, render, type, button } = await setup(api);
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Đau vai');
    el.querySelector<HTMLTextAreaElement>('textarea#note')!.dispatchEvent(new Event('blur'));
    await render();
    pick(el, 5);
    await render();
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Cùi chỏ mỏi');
    el.querySelector<HTMLTextAreaElement>('textarea#note')!.dispatchEvent(new Event('blur'));
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    button('Lưu dở')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(4);
    expect(api.saveExercise).toHaveBeenCalledWith(DATE, 4, { actualRir: null, note: 'Đau vai' });
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 5, { actualRir: null, note: 'Cùi chỏ mỏi' });
  });

  // @BR-f14-chinh-hanh-vi-nho-001 ví dụ 3: ghi chú bài A lỗi, lần ghi kế tiếp là ghi chú bài C thành công → C lưu, A được gửi lại
  it('resends the unsaved note of another exercise after a note save succeeds', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(offline());
    const { el, render, type } = await setup(api);
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Đau vai');
    el.querySelector<HTMLTextAreaElement>('textarea#note')!.dispatchEvent(new Event('blur'));
    await render();
    pick(el, 5);
    await render();
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Ổn');
    el.querySelector<HTMLTextAreaElement>('textarea#note')!.dispatchEvent(new Event('blur'));
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(3);
    expect(api.saveExercise).toHaveBeenNthCalledWith(2, DATE, 5, { actualRir: null, note: 'Ổn' });
    expect(api.saveExercise).toHaveBeenNthCalledWith(3, DATE, 4, { actualRir: null, note: 'Đau vai' });
  });

  // @BR-f14-chinh-hanh-vi-nho-001 ví dụ 4: lần ghi kế tiếp thành công là bỏ buổi → ghi chú vẫn được gửi lại
  it('resends an unsaved note after skipping the session', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(offline());
    const { el, render, type, button } = await setup(api);
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Đau vai');
    el.querySelector<HTMLTextAreaElement>('textarea#note')!.dispatchEvent(new Event('blur'));
    await render();
    button('Bỏ buổi này')!.click();
    await render();
    button('Bỏ buổi')!.click();
    await render();
    expect(api.setStatus).toHaveBeenCalledWith(DATE, 'Skipped');
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: null, note: 'Đau vai' });
  });

  // RIR bài A lưu lỗi chỉ trả RIR của bài A về cũ — không xoá RIR bài B vừa chọn (còn đang gửi)
  it('restores only the failed exercise RIR when a save fails', async () => {
    const api = fakeApi();
    const saveA = new Subject<MySessionLogSummary>();
    const saveB = new Subject<MySessionLogSummary>();
    api.saveExercise.mockReturnValueOnce(saveA as never).mockReturnValueOnce(saveB as never);
    const { el, render, type, button } = await setup(api);
    button('2')!.click(); // bài 4, đang gửi
    pick(el, 5);
    await render();
    button('3')!.click(); // bài 5, đang gửi
    saveA.error(new HttpErrorResponse({ status: 0 }));
    await render();
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Ổn');
    el.querySelector<HTMLTextAreaElement>('textarea#note')!.dispatchEvent(new Event('blur'));
    expect(api.saveExercise).toHaveBeenNthCalledWith(3, DATE, 5, { actualRir: '3', note: 'Ổn' });
  });

  // review: nhật ký tải lại là nguồn đúng cho RIR/ghi chú (vd. máy khác vừa sửa) — bỏ giá trị chờ cũ
  it('takes RIR and note from the reloaded log', async () => {
    const api = fakeApi();
    const { el, render, type, fixture } = await setup(api);
    const fromServer = structuredClone(LOG);
    fromServer.exercises[3].actualRir = '2';
    fromServer.exercises[3].note = 'Máy khác';
    api.sessionLog.mockReturnValue(of(fromServer) as never);
    [...el.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((r) => r.textContent?.trim() === '3')!.click();
    await render();
    fixture.detectChanges();
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    expect(note.value).toBe('Máy khác');
    type(note, 'Ổn');
    note.dispatchEvent(new Event('blur'));
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: '2', note: 'Ổn' });
  });

  // review: đổi bài thì ô ghi chú hiện ghi chú của bài đó, không mang chữ bài trước
  it('shows the selected exercise note when switching exercises', async () => {
    const { el, render, type } = await setup();
    type(el.querySelector<HTMLTextAreaElement>('textarea#note')!, 'Chưa rời ô');
    const items = el.querySelectorAll<HTMLButtonElement>('ol[aria-label="Bài trong buổi"] button');
    items[4].click();
    await render();
    expect(el.querySelector('section[aria-label="Bài đang ghi"] h2')?.textContent?.trim()).toBe('Overhead cable triceps extension');
    expect(el.querySelector<HTMLTextAreaElement>('textarea#note')!.value).toBe('');
    items[0].click();
    await render();
    expect(el.querySelector<HTMLTextAreaElement>('textarea#note')!.value).toBe('');
  });

  it('shows a Vietnamese line when the server cannot be reached', async () => {
    const api = fakeApi();
    api.saveSet.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' })) as never);
    const { el, render, type, fixture } = await setup(api);
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    row.querySelector<HTMLButtonElement>('button')!.click();
    await render();
    fixture.detectChanges();
    expect(el.querySelector('p[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Không kết nối được máy chủ. Thử lại sau.');
  });

  it('sets the session status from the action buttons', async () => {
    const { api, button } = await setup();
    button('Hoàn thành buổi')!.click();
    expect(api.setStatus).toHaveBeenCalledWith(DATE, 'Completed');
    button('Lưu dở')!.click();
    expect(api.setStatus).toHaveBeenLastCalledWith(DATE, 'Draft');
  });

  it('asks before skipping a session that has sets', async () => {
    const { el, api, render, button } = await setup();
    button('Bỏ buổi này')!.click();
    await render();
    expect(api.setStatus).not.toHaveBeenCalled();
    expect(el.querySelector('.confirm')?.textContent?.trim()).toBe('Bỏ buổi sẽ xoá các set đã ghi.');
    button('Giữ lại')!.click();
    await render();
    expect(el.querySelector('.confirm')).toBeNull();
    button('Bỏ buổi này')!.click();
    await render();
    button('Bỏ buổi')!.click();
    expect(api.setStatus).toHaveBeenCalledWith(DATE, 'Skipped');
  });

  it('shows the API error as an alert', async () => {
    const api = fakeApi();
    api.saveSet.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 400, error: { title: 'Mỗi bài tối đa 10 set.', code: 'set_log.too_many' },
    })) as never);
    const { el, render, type, fixture } = await setup(api);
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    row.querySelector<HTMLButtonElement>('button')!.click();
    await render();
    fixture.detectChanges();
    expect(el.querySelector('p[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Mỗi bài tối đa 10 set.');
  });

  // BUG-05 @BR-f12-nhat-ky-checkin-010: set có kg nhưng thiếu reps, bấm "Xong" → báo lỗi, không im lặng
  it('reports a missing reps when a set with kg only is marked done', async () => {
    const { el, api, render, type } = await setup();
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="decimal"]')!, '26');
    row.querySelector<HTMLButtonElement>('button')!.click();
    await render();
    expect(api.saveSet).not.toHaveBeenCalled();
    const block = el.querySelector('section[aria-label="Bài đang ghi"]')!;
    expect(block.querySelector('p[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Nhập số reps của set.');
    const reps = row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!;
    expect(reps.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(reps);
  });

  // BUG-06: lỗi lưu set hiện ngay dưới bảng set của bài đang ghi, đánh dấu ô sai; lỗi máy chủ về sau không kéo focus khỏi chỗ đang gõ
  it('shows a set save error next to the sets and marks the offending input', async () => {
    const api = fakeApi();
    api.saveSet.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 400, error: { title: 'Kg là số từ 0 đến 500, tối đa 2 chữ số thập phân.', code: 'set_log.kg_invalid' },
    })) as never);
    const { el, render, type } = await setup(api);
    const row = el.querySelectorAll('[role="table"] [role="row"]')[2];
    const kg = row.querySelector<HTMLInputElement>('input[inputmode="decimal"]')!;
    const reps = row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!;
    type(kg, '600');
    type(reps, '10');
    const done = row.querySelector<HTMLButtonElement>('button')!;
    done.focus();
    done.click();
    await render();
    const block = el.querySelector('section[aria-label="Bài đang ghi"]')!;
    const alert = block.querySelector<HTMLElement>('.sets + p[role="alert"]');
    expect(alert?.textContent?.trim()).toBe('Chưa lưu được: Kg là số từ 0 đến 500, tối đa 2 chữ số thập phân.');
    expect(el.querySelectorAll('p[role="alert"]').length).toBe(1);
    expect(kg.getAttribute('aria-invalid')).toBe('true');
    expect(kg.getAttribute('aria-describedby')).toBe(alert!.id);
    expect(reps.getAttribute('aria-invalid')).toBeNull();
    expect(document.activeElement).toBe(done);
    // set 1 không bị đánh dấu
    const other = el.querySelectorAll('[role="table"] [role="row"]')[1];
    expect(other.querySelector('input')!.getAttribute('aria-invalid')).toBeNull();
  });

  // Rời ô reps (lưu ngầm) với số sai → đánh dấu ô và báo, không kéo focus về ô đã rời
  it('marks a bad cell without moving focus when the save comes from leaving the reps cell', async () => {
    const { el, api, render, type } = await setup();
    const row = el.querySelectorAll('[role="table"] [role="row"]')[2];
    const reps = row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!;
    type(reps, 'abc');
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    note.focus();
    reps.dispatchEvent(new Event('blur'));
    await render();
    expect(api.saveSet).not.toHaveBeenCalled();
    expect(reps.getAttribute('aria-invalid')).toBe('true');
    expect(el.querySelector('section[aria-label="Bài đang ghi"] p[role="alert"]')?.textContent?.trim()).toMatch(/^Chưa lưu được: /);
    expect(document.activeElement).toBe(note);
  });

  // @BR-f14-chinh-hanh-vi-nho-002
  it('says the phase has ended when the log is blocked by an ended phase', async () => {
    const api = fakeApi({ ...structuredClone(LOG), canEdit: false, blockedCode: 'training_log.phase_ended' });
    const { el } = await setup(api);
    expect(el.querySelector('.blocked')?.textContent?.trim()).toBe('Phase đã kết thúc, không ghi được buổi mới.');
  });

  it('is read-only with a reason when the log cannot be edited', async () => {
    const api = fakeApi({ ...structuredClone(LOG), canEdit: false, blockedCode: 'training_log.phase_not_running' });
    const { el, button } = await setup(api);
    const inputs = [...el.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('section input, section textarea')];
    expect(inputs.length).toBeGreaterThan(0);
    expect(inputs.every((i) => i.disabled)).toBe(true);
    expect(button('Hoàn thành buổi')).toBeNull();
    expect(button('Lưu dở')).toBeNull();
    expect(button('Bỏ buổi này')).toBeNull();
    expect(button('Thêm set')).toBeNull();
    expect(el.querySelector('.blocked')?.textContent?.trim()).toBe('Phase đang tạm dừng, không ghi được buổi mới.');
  });

  it('says there is no session on a day without one', async () => {
    const api = fakeApi(throwError(() => new HttpErrorResponse({ status: 404, error: { code: 'training_log.no_session' } })));
    const { el } = await setup(api);
    expect(el.textContent).toContain('Ngày này không có buổi tập.');
    expect(el.querySelector('section[aria-label="Bài đang ghi"]')).toBeNull();
  });

  // *(suy ra)* hẹp: chỉ bài đã có set như prototype, link quay lại "Lịch tập", "Bài trước"/"Bài tiếp"
  it('on narrow screens lists only logged exercises with back link and stepping', async () => {
    const { el, render, button } = await setup(fakeApi(), 390);
    expect(el.querySelectorAll('ol[aria-label="Bài trong buổi"] > li').length).toBe(3);
    const back = el.querySelector<HTMLAnchorElement>('a.back');
    expect(back?.textContent?.trim()).toBe('Lịch tập');
    expect(back?.getAttribute('href')).toBe('/lich-tap');
    button('Bài tiếp')!.click();
    await render();
    expect(el.querySelector('section[aria-label="Bài đang ghi"] h2')?.textContent?.trim()).toBe('Overhead cable triceps extension');
    button('Bài trước')!.click();
    await render();
    expect(el.querySelector('section[aria-label="Bài đang ghi"] h2')?.textContent?.trim()).toBe('Pec deck');
  });

  // *(suy ra)* thêm dòng set tới tối đa 10
  it('adds set rows up to ten', async () => {
    const { el, render, button } = await setup();
    button('Thêm set')!.click();
    await render();
    expect(el.querySelectorAll('[role="table"] [role="row"]').length).toBe(4);
  });
});
