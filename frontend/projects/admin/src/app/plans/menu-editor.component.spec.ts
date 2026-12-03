import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';
import { FoodListItem } from '../foods/food.models';
import { MenuEditorComponent } from './menu-editor.component';
import { restoreOriginal } from './menu-diff';
import { MealItemModel, MealModel, MenuModel } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

const food = (id: string, name: string, group: FoodListItem['group'], unit: FoodListItem['unit'],
  n: [number, number, number, number] | null, isHidden = false): FoodListItem => ({
  id, name, group, unit, isHidden,
  kcal: n?.[0] ?? null, carb: n?.[1] ?? null, fat: n?.[2] ?? null, protein: n?.[3] ?? null,
});

// Thứ tự như GET /api/admin/foods (sắp theo tên); "Tôm" đang ẩn.
const FOODS: FoodListItem[] = [
  food('f-ca', 'Cá trắng', 'Protein', 'Gram', [90, 0, 1, 20]),
  food('f-com', 'Cơm trắng', 'Carb', 'Gram', [130, 28.7, 0.3, 2.7]),
  food('f-dau', 'Dầu mè', 'Fat', 'Gram', [36, 0, 4, 0]),
  food('f-muoi', 'Muối hồng', 'Other', 'Gram', null),
  food('f-tom', 'Tôm', 'Protein', 'Gram', [99, 0.2, 0.3, 24], true),
  food('f-trung', 'Trứng gà', 'Protein', 'Piece', [72, 0.4, 4.8, 6.3]),
  food('f-uc', 'Ức gà', 'Protein', 'Gram', [120, 0, 2.6, 23]),
];

function item(foodId: string, quantity: number | null, extra: Partial<MealItemModel> = {}): MealItemModel {
  const f = FOODS.find((x) => x.id === foodId)!;
  return {
    foodId, name: f.name, group: f.group, unit: f.unit, quantity,
    per: f.kcal === null ? null : { kcal: f.kcal, carb: f.carb!, fat: f.fat!, protein: f.protein! }, ...extra,
  };
}

const meal = (name: string, items: MealItemModel[], extra: Partial<MealModel> = {}): MealModel =>
  ({ name, startTime: null, endTime: null, items, ...extra });

describe('MenuEditorComponent', () => {
  async function setup(meals: MealModel[], original: MenuModel | null = null, disabled = false) {
    const fixture = TestBed.createComponent(MenuEditorComponent);
    fixture.componentRef.setInput('meals', meals);
    fixture.componentRef.setInput('original', original);
    fixture.componentRef.setInput('foods', FOODS);
    fixture.componentRef.setInput('disabled', disabled);
    fixture.detectChanges();
    await settle();
    const el = fixture.nativeElement as HTMLElement;
    const component = fixture.componentInstance;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    const t = (id: string, root: ParentNode = el) => root.querySelector(`[data-testid="${id}"]`)?.textContent?.trim();
    const rows = () => [...el.querySelectorAll<HTMLTableRowElement>('[data-testid="item-row"]')];
    const mealRow = (name: string) => el.querySelector<HTMLElement>(`[data-testid="meal-row"][data-meal-name="${name}"]`)!;
    const button = (text: string, root: ParentNode = el) =>
      [...root.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const choose = async (row: Element, value: string) => {
      const select = row.querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
      select.value = value;
      select.dispatchEvent(new Event('change'));
      await render();
    };
    const typeQuantity = async (row: Element, value: string) => {
      const input = row.querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await render();
    };
    return { fixture, el, component, render, t, rows, mealRow, button, choose, typeQuantity };
  }

  // @BR-f05b-thuc-don-chi-tieu-017 @BR-f05b-thuc-don-chi-tieu-018: KPI = tổng ngày, 1 chữ số thập phân, dấu phẩy
  it('shows the day totals as the four KPI tiles and the table footer', async () => {
    const { t, el } = await setup([
      meal('Bữa sáng', [item('f-trung', 2)]),
      meal('Bữa trưa', [item('f-uc', 200), item('f-com', 200)]),
    ]);

    expect([...el.querySelectorAll('dl dt')].map((d) => d.textContent?.trim())).toEqual(['Carb', 'Fat', 'Protein', 'Calo']);
    expect(t('menu-kpi-carb')).toBe('58,2'); // 0,8 + 0 + 57,4
    expect(t('menu-kpi-fat')).toBe('15,4'); // 9,6 + 5,2 + 0,6
    expect(t('menu-kpi-protein')).toBe('64,0'); // 12,6 + 46 + 5,4
    expect(t('menu-kpi-kcal')).toBe('644,0'); // 144 + 240 + 260
    expect(el.querySelector('tfoot')?.textContent).toContain('Tổng');
  });

  // @BR-f05b-thuc-don-chi-tieu-018
  it('rounds each item and the meal total only when displaying (3 × 0,04 Fat → 0,0 each, total 0,1)', async () => {
    const { rows, mealRow, t } = await setup([meal('Bữa phụ', [item('f-dau', 1), item('f-dau', 1), item('f-dau', 1)])]);

    expect(rows().map((r) => t('item-fat', r))).toEqual(['0,0', '0,0', '0,0']);
    expect(t('meal-total-fat', mealRow('Bữa phụ'))).toBe('0,1');
  });

  it('renders the prototype header, lead text and the meal header with meal times', async () => {
    const { el, button, mealRow } = await setup([meal('Bữa trưa', [item('f-uc', 200)], { startTime: '12:00', endTime: '13:00' })]);

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Thực đơn theo bữa');
    expect(el.querySelector('.lead')?.textContent?.trim()).toBe(
      'Đổi món thì lượng tự tính lại để giữ đúng lượng đạm, tinh bột hoặc chất béo như món cũ. Dòng tô hồng là món đã đổi hoặc món thêm.');
    expect(button('Chốt làm thực đơn gốc')).toBeDefined();
    expect(button('Về thực đơn gốc')).toBeDefined();
    const head = mealRow('Bữa trưa');
    expect(head.querySelector<HTMLInputElement>('input[aria-label="Giờ bắt đầu Bữa trưa"]')!.value).toBe('12:00');
    expect(head.querySelector<HTMLInputElement>('input[aria-label="Giờ kết thúc Bữa trưa"]')!.value).toBe('13:00');
    expect(head.textContent).toContain('240,0 kcal');
    expect([...el.querySelectorAll('thead th')].map((h) => h.textContent?.trim())).toEqual(['Lượng', 'Thực phẩm', 'Carb', 'Fat', 'Pro', 'Calo', 'Thao tác']);
  });

  // @BR-f05b-thuc-don-chi-tieu-020 @ADR-f05b-thuc-don-chi-tieu-005
  it('swaps Ức gà 200 gram to Cá trắng and recalculates the quantity to keep 46g Protein', async () => {
    const { rows, choose, t, component } = await setup([meal('Bữa trưa', [item('f-uc', 200, { id: 'i1' })])]);

    await choose(rows()[0], 'f-ca');

    const row = rows()[0];
    expect(row.getAttribute('data-food-name')).toBe('Cá trắng');
    expect(row.querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!.value).toBe('230');
    expect(t('item-protein', row)).toBe('46,0');
    expect(component.meals()[0].items[0]).toMatchObject({ foodId: 'f-ca', name: 'Cá trắng', quantity: 230, per: { protein: 20 } });
    expect(component.meals()[0].items[0].id).toBeUndefined(); // món khác = dòng mới, server chụp lại thư viện
  });

  // @BR-f05b-thuc-don-chi-tieu-022
  it('leaves the quantity empty, focuses it and asks for a quantity when the swap cannot convert', async () => {
    const { rows, choose, typeQuantity, el, component } = await setup([meal('Bữa trưa', [item('f-uc', 200)])]);

    await choose(rows()[0], 'f-com');

    const input = rows()[0].querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!;
    expect(input.value).toBe('');
    expect(document.activeElement).toBe(input);
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Nhập lượng cho món mới.');
    expect(component.meals()[0].items[0].quantity).toBeNull();

    await typeQuantity(rows()[0], '150');
    expect(component.meals()[0].items[0].quantity).toBe(150);
    expect(el.querySelector('[role="alert"]')).toBeNull();
  });

  it('accepts a decimal comma for counted units', async () => {
    const { rows, typeQuantity, component, t } = await setup([meal('Bữa sáng', [item('f-trung', 2)])]);

    await typeQuantity(rows()[0], '1,5');

    expect(component.meals()[0].items[0].quantity).toBe(1.5);
    expect(t('item-fat', rows()[0])).toBe('7,2'); // 4,8 × 1,5
  });

  // @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-010
  // @BR-f05b-thuc-don-chi-tieu-010: sửa tên thực phẩm trong thư viện không đổi thực đơn — ô chọn hiện tên bản chụp
  it('shows the snapshot name of an item even after the library renamed the food', async () => {
    const { rows } = await setup([meal('Bữa trưa', [item('f-uc', 200, { name: 'Ức gà (tên lúc thêm)' })])]);
    const select = rows()[0].querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
    expect(select.value).toBe('f-uc');
    expect(select.querySelector('option:checked')?.textContent?.trim()).toBe('Ức gà (tên lúc thêm)');
  });

  it('offers only visible foods, same group first, but keeps the current item even if its food is hidden now', async () => {
    const { rows } = await setup([meal('Bữa trưa', [item('f-tom', 200), item('f-com', 100)])]);

    const tom = rows()[0].querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
    expect(tom.querySelector('option:checked')?.textContent?.trim()).toBe('Tôm');
    expect([...tom.querySelectorAll('optgroup')].map((g) => g.label)).toEqual(['Đạm', 'Tinh bột', 'Chất béo', 'Khác']);
    const com = rows()[1].querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
    expect(com.querySelector('optgroup')?.label).toBe('Tinh bột');
    expect([...com.querySelectorAll('option')].map((o) => o.textContent?.trim())).not.toContain('Tôm');
    expect([...com.querySelectorAll('option')].at(-1)?.textContent?.trim()).toBe('✕ Không chọn (xoá dòng này)');
  });

  // tech-design §3 UI (prototype: extra ? '✕ Bỏ món thêm này' : '✕ Không chọn (xoá dòng này)')
  it('offers "✕ Bỏ món thêm này" for an item added after the pin', async () => {
    const original: MenuModel = {
      meals: [{ id: 'om1', name: 'Bữa trưa', startTime: null, endTime: null, items: [item('f-uc', 200, { id: 'oi1' })] }],
      totals: { kcal: 0, carb: 0, fat: 0, protein: 0 },
    };
    const { rows, choose, component } = await setup([meal('Bữa trưa',
      [item('f-uc', 200, { id: 'i1', originalItemId: 'oi1' }), item('f-com', 100)], { id: 'm1', originalMealId: 'om1' })], original);

    const last = (row: Element) => [...row.querySelectorAll('option')].at(-1)?.textContent?.trim();
    expect(last(rows()[0])).toBe('✕ Không chọn (xoá dòng này)');
    expect(last(rows()[1])).toBe('✕ Bỏ món thêm này');
    await choose(rows()[1], '__none');
    expect(component.meals()[0].items.map((i) => i.name)).toEqual(['Ức gà']);
  });

  // @BR-f05b-thuc-don-chi-tieu-025: món thêm lại giống hệt gốc (ví dụ Hạnh nhân) khớp ở bước 2 → không tô hồng, không phải "món thêm"
  it('does not tag an item re-added exactly as in the original as an extra item', async () => {
    const original: MenuModel = {
      meals: [{ id: 'om1', name: 'Bữa trưa', startTime: null, endTime: null,
        items: [item('f-uc', 200, { id: 'oi1' }), item('f-dau', 10, { id: 'oi2' })] }],
      totals: { kcal: 0, carb: 0, fat: 0, protein: 0 },
    };
    const { rows } = await setup([meal('Bữa trưa',
      [item('f-uc', 200, { id: 'i1', originalItemId: 'oi1' }), item('f-dau', 10)], { id: 'm1', originalMealId: 'om1' })], original);

    const readded = rows()[1];
    expect(readded.classList.contains('differs')).toBe(false);
    expect(readded.querySelector('.tag')?.textContent?.trim()).toBe('Chất béo');
    expect([...readded.querySelectorAll('option')].at(-1)?.textContent?.trim()).toBe('✕ Không chọn (xoá dòng này)');
  });

  // @BR-f05b-thuc-don-chi-tieu-022: "Nhập lượng cho món mới." đi theo dòng khi đổi thứ tự món/bữa
  it('keeps the quantity prompt on the swapped row when items or meals are reordered', async () => {
    const { rows, choose, el, mealRow, render } = await setup([
      meal('Bữa sáng', [item('f-trung', 2)]),
      meal('Bữa trưa', [item('f-uc', 200), item('f-com', 100)]),
    ]);
    const prompted = () => el.querySelector('[role="alert"]')?.closest('[data-testid="item-row"]')?.getAttribute('data-food-name');

    await choose(rows()[1], 'f-com'); // Ức gà → Cơm trắng: không tự tính được lượng
    expect(prompted()).toBe('Cơm trắng');
    const swapped = () => rows().filter((r) => r.querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!.value === '');

    mealRow('Bữa trưa').querySelector<HTMLButtonElement>('button[aria-label="Đưa Cơm trắng xuống"]')!.click();
    await render();
    expect(swapped()).toHaveLength(1);
    expect(el.querySelector('[role="alert"]')?.closest('[data-testid="item-row"]')).toBe(swapped()[0]);

    el.querySelector<HTMLButtonElement>('button[aria-label="Đưa Bữa trưa lên"]')!.click();
    await render();
    expect(el.querySelector('[role="alert"]')?.closest('[data-testid="item-row"]')).toBe(swapped()[0]);
  });

  it('removes an item when "✕ Không chọn" is chosen', async () => {
    const { rows, choose, component } = await setup([meal('Bữa trưa', [item('f-uc', 200), item('f-com', 100)])]);

    await choose(rows()[0], '__none');

    expect(component.meals()[0].items.map((i) => i.name)).toEqual(['Cơm trắng']);
  });

  it('"+ Đạm" adds the first visible Protein food with 100 gram; counted units start at 1', async () => {
    const { button, mealRow, component } = await setup([meal('Bữa trưa', [])]);

    button('+ Đạm', mealRow('Bữa trưa'))!.click();

    expect(component.meals()[0].items).toEqual([expect.objectContaining({ foodId: 'f-ca', quantity: 100, unit: 'Gram' })]);
    expect(button('+ Rau', mealRow('Bữa trưa'))!.disabled).toBe(true); // nhóm Rau không có thực phẩm hiện
  });

  // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025
  it('highlights items that differ from the original menu and meals that lost an item', async () => {
    const original: MenuModel = {
      meals: [
        { id: 'om1', name: 'Bữa sáng', startTime: null, endTime: null, items: [item('f-trung', 2, { id: 'oi1' }), item('f-dau', 20, { id: 'oi2' })] },
        { id: 'om2', name: 'Bữa trưa', startTime: null, endTime: null, items: [item('f-uc', 200, { id: 'oi3' })] },
      ],
      totals: { kcal: 0, carb: 0, fat: 0, protein: 0 },
    };
    const { rows, mealRow } = await setup([
      meal('Bữa sáng', [item('f-trung', 2, { id: 'i1', originalItemId: 'oi1' })], { id: 'm1', originalMealId: 'om1' }),
      meal('Bữa trưa', [item('f-uc', 250, { id: 'i3', originalItemId: 'oi3' })], { id: 'm2', originalMealId: 'om2' }),
    ], original);

    expect(rows().map((r) => r.classList.contains('differs'))).toEqual([false, true]);
    expect(mealRow('Bữa sáng').textContent).toContain('Có món bị bỏ so với thực đơn gốc');
    expect(mealRow('Bữa trưa').textContent).not.toContain('Có món bị bỏ so với thực đơn gốc');
  });

  // @BR-f05b-thuc-don-chi-tieu-027
  it('disables "Về thực đơn gốc" without an original or when nothing differs, and restores the original when clicked', async () => {
    const none = await setup([meal('Bữa trưa', [item('f-uc', 200)])]);
    expect(none.button('Về thực đơn gốc')!.disabled).toBe(true);
    TestBed.resetTestingModule();

    const original: MenuModel = {
      meals: [{ id: 'om1', name: 'Bữa trưa', startTime: '12:00', endTime: '13:00', items: [item('f-uc', 200, { id: 'oi1' })] }],
      totals: { kcal: 240, carb: 0, fat: 5.2, protein: 46 },
    };
    const same = await setup([meal('Bữa trưa', [item('f-uc', 200, { id: 'i1', originalItemId: 'oi1' })],
      { id: 'm1', originalMealId: 'om1', startTime: '12:00', endTime: '13:00' })], original);
    expect(same.button('Về thực đơn gốc')!.disabled).toBe(true);
    TestBed.resetTestingModule();

    const changed = await setup([meal('Bữa trưa', [item('f-ca', 230, { id: 'i2', originalItemId: 'oi1' })],
      { id: 'm1', originalMealId: 'om1' }), meal('Bữa khuya', [])], original);
    changed.button('Về thực đơn gốc')!.click();
    await changed.render();
    expect(changed.component.meals()).toEqual(restoreOriginal(original));
    expect(changed.rows().some((r) => r.classList.contains('differs'))).toBe(false);
  });

  // @ADR-f05b-thuc-don-chi-tieu-006
  it('emits pinRequested from "Chốt làm thực đơn gốc", disabled while the menu is empty', async () => {
    const empty = await setup([]);
    expect(empty.button('Chốt làm thực đơn gốc')!.disabled).toBe(true);
    TestBed.resetTestingModule();

    const { button, component } = await setup([meal('Bữa trưa', [item('f-uc', 200)])]);
    const pinned = vi.fn();
    component.pinRequested.subscribe(pinned);
    button('Chốt làm thực đơn gốc')!.click();
    expect(pinned).toHaveBeenCalledTimes(1);
  });

  // @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-006
  it('adds, renames, reorders and removes meals and items', async () => {
    const { el, button, render, component } = await setup([meal('Bữa sáng', [item('f-trung', 2), item('f-uc', 100)])]);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    button('+ Thêm bữa')!.click();
    await render();
    expect(component.meals().map((m) => m.name)).toEqual(['Bữa sáng', 'Bữa 2']);

    const name = el.querySelector<HTMLInputElement>('input[aria-label="Tên bữa 2"]')!;
    name.value = 'Bữa trưa';
    name.dispatchEvent(new Event('input'));
    await render();
    el.querySelector<HTMLButtonElement>('button[aria-label="Đưa Bữa trưa lên"]')!.click();
    await render();
    expect(component.meals().map((m) => m.name)).toEqual(['Bữa trưa', 'Bữa sáng']);

    el.querySelector<HTMLButtonElement>('button[aria-label="Đưa Ức gà lên"]')!.click();
    await render();
    expect(component.meals()[1].items.map((i) => i.name)).toEqual(['Ức gà', 'Trứng gà']);

    el.querySelector<HTMLButtonElement>('button[aria-label="Xoá Bữa trưa"]')!.click();
    await render();
    expect(confirm).toHaveBeenCalledWith('Xoá Bữa trưa? Các món trong bữa cũng bị xoá.');
    expect(component.meals().map((m) => m.name)).toEqual(['Bữa sáng']);
    confirm.mockRestore();
  });

  // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ bắt đầu là hợp lệ (OQ-08)
  it('stores an empty meal time as null', async () => {
    const { mealRow, render, component } = await setup([meal('Bữa trưa', [], { startTime: '12:00', endTime: '13:00' })]);

    const end = mealRow('Bữa trưa').querySelector<HTMLInputElement>('input[aria-label="Giờ kết thúc Bữa trưa"]')!;
    end.value = '';
    end.dispatchEvent(new Event('change'));
    await render();

    expect(component.meals()[0]).toMatchObject({ startTime: '12:00', endTime: null });
  });

  it('disables every control while disabled (học viên đã kết thúc / đang lưu)', async () => {
    const { el } = await setup([meal('Bữa trưa', [item('f-uc', 200)])], null, true);

    expect(el.querySelector('fieldset')!.disabled).toBe(true);
  });
});
