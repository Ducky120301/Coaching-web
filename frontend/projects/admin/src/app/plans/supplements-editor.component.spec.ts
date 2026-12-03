import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { SupplementModel } from './plan.models';
import { SupplementsEditorComponent } from './supplements-editor.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const supp = (name: string, group: SupplementModel['group'], dose: string | null = null, timing: string | null = null): SupplementModel =>
  ({ name, dose, group, timing });

describe('SupplementsEditorComponent', () => {
  async function setup(list: SupplementModel[], disabled = false) {
    const fixture = TestBed.createComponent(SupplementsEditorComponent);
    fixture.componentRef.setInput('supplements', list);
    fixture.componentRef.setInput('disabled', disabled);
    fixture.detectChanges();
    await settle();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    const type = async (label: string, value: string) => {
      const input = el.querySelector<HTMLInputElement>(`input[aria-label="${label}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await render();
    };
    const click = async (label: string) => {
      el.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!.click();
      await render();
    };
    return { fixture, el, component: fixture.componentInstance, render, type, click };
  }

  // @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
  it('shows the four groups in order with their schedule label', async () => {
    const { el } = await setup([]);

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Thực phẩm bổ sung');
    expect([...el.querySelectorAll('h3')].map((h) => h.textContent?.trim())).toEqual(['Pre-workout', 'Post-workout', 'Vitamin', 'Vi chất']);
    expect([...el.querySelectorAll('.schedule')].map((s) => s.textContent?.trim())).toEqual(['Chỉ ngày tập', 'Chỉ ngày tập', 'Hằng ngày', 'Hằng ngày']);
  });

  // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031
  it('adds a row to a group and edits name, dose and timing (empty dose/timing → null)', async () => {
    const { click, type, component } = await setup([]);

    await click('Thêm thực phẩm bổ sung Vitamin');
    await type('Tên Vitamin 1', 'Vitamin D3 & K2');
    await type('Liều dùng Vitamin 1', '1 pill');
    await type('Thời điểm Vitamin 1', '');

    expect(component.supplements()).toEqual([{ name: 'Vitamin D3 & K2', dose: '1 pill', group: 'Vitamin', timing: null }]);
  });

  // @BR-f05b-thuc-don-chi-tieu-034: gửi lên = các nhóm nối theo thứ tự, giữ thứ tự trong nhóm
  it('keeps the list ordered by group, then by the coach order inside each group', async () => {
    const { click, component } = await setup([
      supp('Vitamin C', 'Vitamin', '1000mg'), supp('Creatine', 'PreWorkout', '5 gram'), supp('Vitamin D3 & K2', 'Vitamin'),
      supp('Glutamine', 'PostWorkout'),
    ]);

    await click('Đưa Vitamin D3 & K2 lên');

    expect(component.supplements().map((s) => s.name)).toEqual(['Creatine', 'Glutamine', 'Vitamin D3 & K2', 'Vitamin C']);
    await click('Xoá Glutamine');
    expect(component.supplements().map((s) => s.name)).toEqual(['Creatine', 'Vitamin D3 & K2', 'Vitamin C']);
  });

  it('shows "Chưa có." in an empty group and disables everything while disabled', async () => {
    const { el } = await setup([supp('Creatine', 'PreWorkout')], true);

    expect([...el.querySelectorAll('.none')].map((n) => n.textContent?.trim())).toEqual(['Chưa có.', 'Chưa có.', 'Chưa có.']);
    expect(el.querySelector('fieldset')!.disabled).toBe(true);
  });
});
