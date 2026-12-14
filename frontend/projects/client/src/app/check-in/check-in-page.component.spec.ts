import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, ParamMap, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject, of, throwError } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { MyTrackingApi } from '../tracking/my-tracking.api';
import { MyCheckIn } from '../tracking/my-tracking.models';
import { CheckInPageComponent } from './check-in-page.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

/** Dữ liệu mẫu theo prototype HvCheckIn: Thứ Hai 23/11, tuần 2, ngày nghỉ; 7 ngày gần nhất (API trả cũ → mới). */
const CHECK_IN: MyCheckIn = {
  date: '2026-11-23', weekNumber: 2,
  values: { weightKg: 72.2, steps: 4210, sleepHours: 7, trainingAdherence: 9, dietAdherence: 8, waistCm: null },
  note: null, savedAt: '2026-11-23T01:00:00+00:00', metrics: ['Weight', 'Steps', 'Sleep', 'Adherence'], actualSession: null,
  recent: [
    { date: '2026-11-17', weightKg: 72.6, steps: 11200, sleepHours: 7 },
    { date: '2026-11-18', weightKg: 72.5, steps: 10450, sleepHours: 7.5 },
    { date: '2026-11-19', weightKg: 72.3, steps: 12100, sleepHours: 6.5 },
    { date: '2026-11-20', weightKg: 72.4, steps: null, sleepHours: null },
    { date: '2026-11-21', weightKg: 72.6, steps: 9800, sleepHours: 7.2 },
    { date: '2026-11-22', weightKg: 72.2, steps: 10900, sleepHours: 7.4 },
    { date: '2026-11-23', weightKg: 72.2, steps: 4210, sleepHours: 7 },
  ],
  canEdit: true, blockedCode: null,
};

function fakeApi(data: Partial<MyCheckIn> = {}) {
  return {
    checkIn: vi.fn((date: string) => of({ ...structuredClone(CHECK_IN), date, ...data })),
    saveCheckIn: vi.fn((date: string) => of({ ...structuredClone(CHECK_IN), date, ...data })),
  };
}

describe('CheckInPageComponent', () => {
  beforeEach(() => {
    // 10:00 ngày 23/11/2026 giờ Việt Nam
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-11-23T03:00:00Z'));
  });
  afterEach(() => vi.useRealTimers());

  async function setup(api = fakeApi(), query: Record<string, string> = {}) {
    const params = new BehaviorSubject<ParamMap>(convertToParamMap(query));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: params.asObservable() } },
        { provide: MyTrackingApi, useValue: api },
      ],
    });
    const fixture = TestBed.createComponent(CheckInPageComponent);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    await render();
    const input = (label: string) => {
      const id = [...el.querySelectorAll('label')].find((l) => l.textContent?.trim() === label)?.getAttribute('for');
      return id ? el.querySelector<HTMLInputElement>(`#${id}`) : null;
    };
    const type = (target: HTMLInputElement | HTMLTextAreaElement, value: string) => {
      target.value = value;
      target.dispatchEvent(new Event('input'));
    };
    const group = (legend: string) =>
      [...el.querySelectorAll('fieldset')].find((f) => f.querySelector('legend')?.textContent?.trim() === legend)!;
    const checked = (legend: string) =>
      [...group(legend).querySelectorAll('[role="radio"]')].filter((r) => r.getAttribute('aria-checked') === 'true').map((r) => r.textContent?.trim());
    const pick = (legend: string, v: string) =>
      [...group(legend).querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((r) => r.textContent?.trim() === v)!.click();
    const submit = () => [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.trim() === 'Lưu check-in') ?? null;
    return { fixture, el, api, params, render, input, type, checked, pick, submit };
  }

  it('shows today’s check-in like the prototype', async () => {
    const { el, api, input, checked } = await setup();
    expect(api.checkIn).toHaveBeenCalledWith('2026-11-23');
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Check-in hôm nay');
    expect(el.querySelector('header p')?.textContent?.trim()).toBe('Thứ Hai 23/11, tuần 2. Ngày nghỉ theo lịch.');
    expect(input('Cân nặng (kg)')?.value).toBe('72,2');
    expect(input('Bước')?.value).toBe('4.210');
    expect(input('Ngủ (giờ)')?.value).toBe('7,0');
    expect(input('Cân nặng (kg)')?.getAttribute('inputmode')).toBe('decimal');
    expect(input('Bước')?.getAttribute('inputmode')).toBe('numeric');
    expect(el.textContent).toContain('Bước chân có thể cập nhật lại vào cuối ngày.');
    expect(el.querySelectorAll('[role="radiogroup"]').length).toBe(2);
    expect(checked('Tuân thủ tập (1–10)')).toEqual(['9']);
    expect(checked('Tuân thủ ăn (1–10)')).toEqual(['8']);
    expect(el.querySelector('.session')?.textContent?.trim())
      .toBe('Buổi tập hôm nay: ngày nghỉ (lấy từ lịch). Nếu bạn có tập bù, hãy ghi trong nhật ký buổi tập.');
    expect(el.querySelector<HTMLTextAreaElement>('textarea')?.getAttribute('placeholder')).toBe('Đau mỏi, ăn ngoài, ngủ không sâu…');
    expect(input('Vòng eo (cm)')).toBeNull();
    // offline ngoài phạm vi MVP
    expect(el.textContent).not.toContain('Chưa lưu. Nếu mất mạng');
    expect(el.querySelector('[role="status"]')).toBeNull();
    expect(el.querySelector<HTMLAnchorElement>('a.back')?.getAttribute('href')).toBe('/hom-nay');
  });

  // @BR-f12-nhat-ky-checkin-039: ngày đã qua vẫn check-in được — *(suy ra)* tiêu đề "Check-in dd/MM"
  it('opens another day from ?ngay= and follows query changes', async () => {
    const { el, api, params, render } = await setup(fakeApi(), { ngay: '2026-11-20' });
    expect(api.checkIn).toHaveBeenCalledWith('2026-11-20');
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Check-in 20/11');
    expect(el.querySelector('header p')?.textContent?.trim()).toBe('Thứ Sáu 20/11, tuần 2. Ngày nghỉ theo lịch.');
    params.next(convertToParamMap({ ngay: '2026-11-23' }));
    await render();
    expect(api.checkIn).toHaveBeenLastCalledWith('2026-11-23');
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Check-in hôm nay');
  });

  // @BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044: buổi thực tế theo nhật ký, chưa có nhật ký → buổi theo lịch
  it('describes the actual session of the day', async () => {
    const done = await setup(fakeApi({ actualSession: { name: 'Push', status: 'Completed' } }));
    expect(done.el.querySelector('header p')?.textContent?.trim()).toBe('Thứ Hai 23/11, tuần 2. Buổi Push.');
    expect(done.el.querySelector('.session')?.textContent?.trim()).toBe('Buổi tập hôm nay: Push, hoàn thành.');
    TestBed.resetTestingModule();
    const planned = await setup(fakeApi({ actualSession: { name: 'Push', status: 'NotLogged' } }));
    expect(planned.el.querySelector('.session')?.textContent?.trim()).toBe('Buổi tập hôm nay: Push (theo lịch, chưa ghi nhật ký).');
  });

  // *(suy ra)* ô vòng eo chỉ khi coach yêu cầu chỉ số Waist
  it('shows the waist field only when the coach asks for it', async () => {
    const { input } = await setup(fakeApi({
      metrics: ['Weight', 'Steps', 'Sleep', 'Adherence', 'Waist'],
      values: { ...CHECK_IN.values, waistCm: 80.5 },
    }));
    expect(input('Vòng eo (cm)')?.value).toBe('80,5');
  });

  // @BR-f12-nhat-ky-checkin-029: lưu thay toàn bộ giá trị — gửi đủ các chỉ số, ô trống → null
  it('saves the whole check-in and confirms it', async () => {
    const { el, api, submit, render } = await setup();
    submit()!.click();
    await render();
    expect(api.saveCheckIn).toHaveBeenCalledWith('2026-11-23', {
      weightKg: 72.2, steps: 4210, sleepHours: 7, trainingAdherence: 9, dietAdherence: 8, waistCm: null, note: null,
    });
    expect(el.querySelector('[role="status"]')?.textContent?.trim()).toBe('Đã lưu check-in 23/11 lên máy chủ.');
  });

  it('sends what the student typed and picked', async () => {
    const { el, api, input, type, pick, checked, submit, render } = await setup();
    type(input('Cân nặng (kg)')!, '72.5');
    type(input('Bước')!, '10.900');
    type(input('Ngủ (giờ)')!, '');
    pick('Tuân thủ tập (1–10)', '7');
    type(el.querySelector('textarea')!, '  Ăn ngoài  ');
    await render();
    expect(checked('Tuân thủ tập (1–10)')).toEqual(['7']);
    submit()!.click();
    await render();
    expect(api.saveCheckIn).toHaveBeenCalledWith('2026-11-23', {
      weightKg: 72.5, steps: 10900, sleepHours: null, trainingAdherence: 7, dietAdherence: 8, waistCm: null, note: 'Ăn ngoài',
    });
  });

  it('does not call the API when a number cannot be read', async () => {
    const { el, api, input, type, submit, render } = await setup();
    type(input('Cân nặng (kg)')!, 'abc');
    submit()!.click();
    await render();
    expect(api.saveCheckIn).not.toHaveBeenCalled();
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Số không hợp lệ.');
  });

  // @BR-f12-nhat-ky-checkin-031: lỗi giới hạn từ server hiện nguyên câu *(suy ra)*
  it('shows the server message when the check-in is rejected', async () => {
    const api = fakeApi();
    api.saveCheckIn.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 400, error: { code: 'checkin.value_invalid', detail: 'Cân nặng phải từ 20 đến 300 kg.' },
    })) as never);
    const { el, submit, render } = await setup(api);
    submit()!.click();
    await render();
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Cân nặng phải từ 20 đến 300 kg.');
    expect(el.querySelector('[role="status"]')).toBeNull();
  });

  it('shows a Vietnamese line when the server cannot be reached', async () => {
    const api = fakeApi();
    api.saveCheckIn.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' })) as never);
    const { el, submit, render } = await setup(api);
    submit()!.click();
    await render();
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Chưa lưu được: Không kết nối được máy chủ. Thử lại sau.');
  });

  // @BR-f12-nhat-ky-checkin-039: dòng bảng mở check-in ngày đó để sửa *(suy ra)*
  it('lists the last 7 days newest first, each row linking to that day', async () => {
    const { el } = await setup();
    expect(el.querySelector('section h2#h-7')?.textContent?.trim()).toBe('7 ngày gần nhất');
    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe('h-7');
    expect([...el.querySelectorAll('thead th')].map((t) => t.textContent?.trim())).toEqual(['Ngày', 'Cân', 'Bước', 'Ngủ']);
    const rows = [...el.querySelectorAll('tbody tr')].map((r) => [...r.querySelectorAll('th, td')].map((c) => c.textContent?.trim()));
    expect(rows).toEqual([
      ['T2 23/11', '72,2', '4.210', '7,0'],
      ['CN 22/11', '72,2', '10.900', '7,4'],
      ['T7 21/11', '72,6', '9.800', '7,2'],
      ['T6 20/11', '72,4', 'chưa nhập', 'chưa nhập'],
      ['T5 19/11', '72,3', '12.100', '6,5'],
      ['T4 18/11', '72,5', '10.450', '7,5'],
      ['T3 17/11', '72,6', '11.200', '7,0'],
    ]);
    expect(el.querySelector<HTMLAnchorElement>('tbody tr:nth-child(4) th a')?.getAttribute('href')).toBe('/check-in?ngay=2026-11-20');
  });

  it('is read-only after coaching ended', async () => {
    const { el, input, submit } = await setup(fakeApi({ canEdit: false, blockedCode: 'training_log.coaching_ended' }));
    expect(el.textContent).toContain('Bạn đã kết thúc coaching.');
    expect(submit()).toBeNull();
    expect(input('Cân nặng (kg)')?.disabled).toBe(true);
    expect(el.querySelector<HTMLTextAreaElement>('textarea')?.disabled).toBe(true);
    expect([...el.querySelectorAll<HTMLButtonElement>('[role="radio"]')].every((b) => b.disabled)).toBe(true);
  });

  // (suy ra) ngày khác hôm nay: nhãn "Buổi tập ngày dd/MM:"
  it('labels the session block with the date for another day', async () => {
    const { el } = await setup(fakeApi(), { ngay: '2026-11-20' });
    expect(el.querySelector('.session')?.textContent?.trim())
      .toBe('Buổi tập ngày 20/11: ngày nghỉ (lấy từ lịch). Nếu bạn có tập bù, hãy ghi trong nhật ký buổi tập.');
  });

  it('shows the future-day line and keeps the form read-only', async () => {
    const { el, input, submit } = await setup(fakeApi({ canEdit: false, blockedCode: 'training_log.future_day' }));
    expect(el.textContent).toContain('Chưa tới ngày này.');
    expect(submit()).toBeNull();
    expect(input('Cân nặng (kg)')?.disabled).toBe(true);
  });

  // switchMap: phản hồi chậm của ngày trước không điền vào form ngày hiện tại
  it('ignores a slow response of the previous day', async () => {
    const first = new Subject<MyCheckIn>();
    const api = fakeApi();
    api.checkIn.mockImplementation(((date: string) => date === '2026-11-20'
      ? first.asObservable()
      : of({ ...structuredClone(CHECK_IN), date, values: { ...CHECK_IN.values, weightKg: 70 } })) as never);
    const { api: a, params, render, input } = await setup(api, { ngay: '2026-11-20' });
    params.next(convertToParamMap({ ngay: '2026-11-22' }));
    await render();
    expect(input('Cân nặng (kg)')?.value).toBe('70,0');
    first.next({ ...structuredClone(CHECK_IN), date: '2026-11-20', values: { ...CHECK_IN.values, weightKg: 65 } });
    await render();
    expect(a.checkIn).toHaveBeenCalledTimes(2);
    expect(input('Cân nặng (kg)')?.value).toBe('70,0');
  });
});
