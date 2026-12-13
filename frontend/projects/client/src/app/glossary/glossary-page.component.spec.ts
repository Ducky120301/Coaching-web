import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { GLOSSARY } from './glossary.data';
import { GlossaryPageComponent } from './glossary-page.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

describe('GlossaryPageComponent', () => {
  async function setup() {
    const fixture = TestBed.createComponent(GlossaryPageComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    return { el, render };
  }

  // @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: dữ liệu tĩnh của prototype, không gọi API, không cần phase
  it('renders every group of the prototype glossary', async () => {
    const { el } = await setup();
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Thuật ngữ');
    expect(el.querySelector('header p')?.textContent?.trim()).toBe('Các từ coach dùng trong giáo án của bạn. Bấm vào một nhóm để xem nhanh.');
    const chips = [...el.querySelectorAll('[role="tab"]')].map((c) => c.textContent?.trim());
    expect(chips).toEqual(['Tất cả', ...GLOSSARY.map((g) => g.cat)]);
    expect(el.querySelectorAll('section.group').length).toBe(GLOSSARY.length);
    const rir = [...el.querySelectorAll('dt')].find((d) => d.textContent?.trim() === 'RIR')!;
    expect(rir.nextElementSibling?.textContent).toContain('Reps In Reserve');
    // điều khoản không có ví dụ → không có ô ví dụ
    const superset = [...el.querySelectorAll('dt')].find((d) => d.textContent?.trim() === 'SuperSet')!;
    expect(superset.parentElement?.querySelectorAll('dd').length).toBe(1);
  });

  // Lọc theo nhóm là thao tác UI thuần (to-bdd: LOẠI #2 → component test)
  it('filters by one group', async () => {
    const { el, render } = await setup();
    const tab = [...el.querySelectorAll('[role="tab"]')].find((c) => c.textContent?.trim() === 'Cường độ') as HTMLButtonElement;
    tab.click();
    await render();
    expect(tab.getAttribute('aria-selected')).toBe('true');
    expect([...el.querySelectorAll('section.group h2')].map((h) => h.textContent?.trim())).toEqual(['Cường độ']);
  });
});
