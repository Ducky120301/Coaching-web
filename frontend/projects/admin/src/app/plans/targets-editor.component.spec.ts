import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { CheckInMetricCode, TargetsModel } from './plan.models';
import { formatTarget, parseTarget } from './target-text';
import { TargetsEditorComponent } from './targets-editor.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const EMPTY: TargetsModel = { steps: null, sleep: null, water: null, salt: null, weight: null };
const DEFAULT_METRICS: CheckInMetricCode[] = ['Weight', 'Steps', 'Sleep', 'Adherence'];

describe('TargetsEditorComponent', () => {
  async function setup(targets: TargetsModel = EMPTY, metrics: CheckInMetricCode[] = DEFAULT_METRICS, disabled = false) {
    const fixture = TestBed.createComponent(TargetsEditorComponent);
    fixture.componentRef.setInput('targets', targets);
    fixture.componentRef.setInput('checkInMetrics', metrics);
    fixture.componentRef.setInput('disabled', disabled);
    const valid: boolean[] = [];
    fixture.componentInstance.valid.subscribe((v) => valid.push(v));
    fixture.detectChanges();
    await settle();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    const input = (label: string) => {
      const l = [...el.querySelectorAll('label')].find((x) => x.textContent?.trim() === label)!;
      return el.querySelector<HTMLInputElement>(`#${l.htmlFor}`)!;
    };
    const change = async (label: string, value: string) => {
      const i = input(label);
      i.value = value;
      i.dispatchEvent(new Event('change'));
      await render();
    };
    const errorOf = (label: string) => input(label).parentElement!.querySelector('[role="alert"]')?.textContent?.trim();
    const checkbox = (label: string) =>
      [...el.querySelectorAll('fieldset.checkin label')].find((x) => x.textContent?.trim() === label)!.querySelector('input') as HTMLInputElement;
    return { fixture, el, component: fixture.componentInstance, render, input, change, errorOf, checkbox, valid };
  }

  it('shows the five target fields (prototype + suy ra) with their placeholders', async () => {
    const { el, input } = await setup();

    expect([...el.querySelectorAll('.field > label')].map((l) => l.textContent?.trim()))
      .toEqual(['Chỉ tiêu bước mỗi ngày', 'Giấc ngủ', 'Cân nặng', 'Nước', 'Muối']);
    expect(['Chỉ tiêu bước mỗi ngày', 'Giấc ngủ', 'Cân nặng', 'Nước', 'Muối'].map((l) => input(l).placeholder))
      .toEqual(['Vd: 10.000–12.000', 'Vd: Từ 7 giờ', 'Vd: Giảm 0,2–0,3 kg/tuần', 'Vd: 3 lít', 'Vd: Từ 5 gram']);
    expect(input('Cân nặng').maxLength).toBe(200);
    expect(input('Nước').classList.contains('big')).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-036: "10.000–12.000" → khoảng có cả từ và đến
  it('parses a typed target into the model and reports valid', async () => {
    const { change, component, valid } = await setup();

    await change('Chỉ tiêu bước mỗi ngày', '10.000–12.000');

    expect(component.targets().steps).toEqual({ kind: 'Range', from: 10000, to: 12000 });
    expect(valid.at(-1)).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-036: chữ không đọc được → lỗi ngay dưới ô, không đổi model, chặn lưu
  it('shows the parse error under the field, keeps the typed text and reports invalid', async () => {
    const { change, component, valid, errorOf, input } = await setup();

    await change('Muối', 'khoảng 5 gram');

    const parsed = parseTarget('salt', 'khoảng 5 gram');
    expect(parsed.ok).toBe(false);
    expect(errorOf('Muối')).toBe(parsed.ok ? '' : parsed.error);
    expect(input('Muối').value).toBe('khoảng 5 gram');
    expect(component.targets().salt).toBeNull();
    expect(valid.at(-1)).toBe(false);

    await change('Muối', '');
    expect(errorOf('Muối')).toBeUndefined();
    expect(valid.at(-1)).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-035: model → chữ theo đúng mẫu formatTarget
  it('writes the saved targets back as text', async () => {
    const sleep = { kind: 'AtLeast' as const, from: 7, to: null };
    const water = { kind: 'Exact' as const, from: 3, to: null };
    const { input } = await setup({ ...EMPTY, sleep, water, weight: 'Giảm 0,2–0,3 kg/tuần' });

    expect(input('Giấc ngủ').value).toBe(formatTarget('sleep', sleep));
    expect(input('Nước').value).toBe(formatTarget('water', water));
    expect(input('Cân nặng').value).toBe('Giảm 0,2–0,3 kg/tuần');
    expect(input('Chỉ tiêu bước mỗi ngày').value).toBe('');
  });

  // @BR-f05b-thuc-don-chi-tieu-042: cân nặng là chữ tự do; trống → null
  it('keeps the weight target as free text', async () => {
    const { change, component } = await setup();

    await change('Cân nặng', 'Giảm 0,2–0,3 kg/tuần');
    expect(component.targets().weight).toBe('Giảm 0,2–0,3 kg/tuần');
    await change('Cân nặng', '   ');
    expect(component.targets().weight).toBeNull();
  });

  // @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-045 @BR-f05b-thuc-don-chi-tieu-046
  it('lists the five check-in metrics, ticks the chosen ones and keeps the fixed order when toggling', async () => {
    const { el, checkbox, render, component } = await setup();

    expect(el.querySelector('legend')?.textContent?.trim()).toBe('Học viên check-in hằng ngày');
    expect([...el.querySelectorAll('fieldset.checkin label')].map((l) => [l.textContent?.trim(), l.querySelector('input')!.checked])).toEqual([
      ['Cân nặng', true], ['Bước', true], ['Ngủ', true], ['Tuân thủ tập và ăn', true], ['Vòng eo (mỗi tuần)', false],
    ]);

    checkbox('Vòng eo (mỗi tuần)').click();
    await render();
    checkbox('Cân nặng').click();
    await render();
    expect(component.checkInMetrics()).toEqual(['Steps', 'Sleep', 'Adherence', 'Waist']);
  });

  it('shows a server error next to its field', async () => {
    const { fixture, render, errorOf } = await setup();

    fixture.componentRef.setInput('serverErrors', { water: 'Chỉ tiêu nước không được âm.' });
    await render();

    expect(errorOf('Nước')).toBe('Chỉ tiêu nước không được âm.');
  });

  it('disables every control while disabled', async () => {
    const { el } = await setup(EMPTY, DEFAULT_METRICS, true);

    expect(el.querySelector<HTMLFieldSetElement>('fieldset.edit-area')!.disabled).toBe(true);
  });
});
