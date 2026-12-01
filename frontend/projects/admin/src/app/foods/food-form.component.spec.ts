import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it, vi } from 'vitest';
import { FIX_FIELDS, FoodFormComponent, PARTIAL_NUTRITION, VERSION_CONFLICT } from './food-form.component';
import { FoodDetail } from './food.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/admin/foods';

function detail(overrides: Partial<FoodDetail> = {}): FoodDetail {
  return {
    id: 'f4', name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 22.5,
    isHidden: false, version: 'AAAAAAAAB9E=', ...overrides,
  };
}

describe('FoodFormComponent', () => {
  function setup(mode: 'create' | 'edit', id?: string) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(FoodFormComponent);
    fixture.componentRef.setInput('mode', mode);
    if (id) fixture.componentRef.setInput('id', id);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const fill = (selector: string, value: string) => {
      const c = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
      c.value = value;
      c.dispatchEvent(new Event(c instanceof HTMLSelectElement ? 'change' : 'input'));
      fixture.detectChanges();
    };
    const value = (selector: string) => (el.querySelector(selector) as HTMLInputElement).value;
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const save = () => {
      el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      fixture.detectChanges();
    };
    const fillValid = () => {
      fill('#food-name', 'Ức gà (cân sống)');
      fill('#food-group', 'Protein');
      fill('#food-unit', 'Gram');
    };
    return { fixture, el, http, render, fill, value, button, save, fillValid, navigate };
  }

  async function created() {
    const s = setup('create');
    await s.render();
    return s;
  }

  async function edited() {
    const s = setup('edit', 'f4');
    s.http.expectOne(`${URL}/f4`).flush(detail());
    await s.render();
    return s;
  }

  // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-006
  it('creates a food with its group, unit and nutrition typed with comma or dot, then returns to the library', async () => {
    const { el, http, render, fill, save, navigate } = await created();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Thêm thực phẩm');
    expect(el.querySelector('.crumbs a')?.getAttribute('href')).toBe('/thu-vien/thuc-pham');
    expect([...el.querySelectorAll('label')].map((l) => l.textContent?.replace(' *', '').trim()))
      .toEqual(['Tên thực phẩm', 'Nhóm', 'Đơn vị tính', 'kcal', 'Carb (g)', 'Fat (g)', 'Protein (g)']);
    expect([...el.querySelectorAll('#food-group option')].map((o) => o.textContent?.trim()))
      .toEqual(['Chọn…', 'Đạm', 'Tinh bột', 'Chất béo', 'Trái cây', 'Rau', 'Khác']);
    expect([...el.querySelectorAll('#food-unit option')].map((o) => o.textContent?.trim()))
      .toEqual(['Chọn…', 'gram', 'quả', 'scoop', 'muỗng', 'thìa']);
    expect(el.querySelector('#food-name')?.getAttribute('maxlength')).toBe('100');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng');
    expect(el.querySelector('.hint')?.textContent?.trim()).toBe('Để trống cả 4 ô nếu là gia vị không tính macro.');

    // @BR-f04-thu-vien-thuc-pham-005: tiêu đề khối đổi theo đơn vị
    fill('#food-unit', 'Piece');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng trên 1 quả');
    fill('#food-unit', 'Gram');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng trên 100g');

    fill('#food-name', '  Ức gà (cân sống) ');
    fill('#food-group', 'Protein');
    fill('#food-kcal', '120');
    fill('#food-carb', '0');
    fill('#food-fat', '2,6');
    fill('#food-protein', '22.5');
    save();

    const req = http.expectOne({ method: 'POST', url: URL });
    expect(req.request.body).toEqual({
      name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 22.5,
    });
    req.flush(detail({ id: 'new1' }), { status: 201, statusText: 'Created' });
    await render();

    expect(navigate).toHaveBeenCalledWith('/thu-vien/thuc-pham');
  });

  // @BR-f04-thu-vien-thuc-pham-007: trống cả 4 → không tính macro (null), khác với 0
  it('sends no nutrition when all four boxes are empty', async () => {
    const { http, fill, save } = await created();
    fill('#food-name', 'Muối hồng');
    fill('#food-group', 'Other');
    fill('#food-unit', 'Gram');
    save();

    expect(http.expectOne({ method: 'POST', url: URL }).request.body).toEqual({
      name: 'Muối hồng', group: 'Other', unit: 'Gram', kcal: null, carb: null, fat: null, protein: null,
    });
  });

  // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-006
  it('marks missing name, group, unit and unreadable, negative or too precise numbers without calling the API', async () => {
    const { el, http, fill, save } = await created();

    fill('#food-name', '   ');
    fill('#food-kcal', '120');
    fill('#food-carb', 'abc');
    fill('#food-fat', '-1');
    fill('#food-protein', '23,456');
    save();

    http.expectNone({ method: 'POST', url: URL });
    expect([...el.querySelectorAll('.field-err')].map((e) => e.textContent?.trim())).toEqual([
      'Nhập tên thực phẩm.', 'Chọn nhóm.', 'Chọn đơn vị tính.', 'Nhập một số, VD: 2,6.', 'Số liệu không được âm.', 'Tối đa 2 chữ số thập phân.',
    ]);
    expect(el.querySelector('#food-name')?.getAttribute('aria-invalid')).toBe('true');
    expect(el.querySelector('#food-fat')?.classList.contains('err')).toBe(true);
    expect(el.querySelector('#food-kcal')?.classList.contains('err')).toBe(false);
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe(FIX_FIELDS);

    fill('#food-fat', '2,6');
    expect(el.querySelector('#food-fat')?.classList.contains('err')).toBe(false);
  });

  // @BR-f04-thu-vien-thuc-pham-007: thiếu một phần số liệu → không lưu
  it('asks for all four numbers or none when only some are filled', async () => {
    const { el, http, fill, save, fillValid } = await created();
    fillValid();
    fill('#food-kcal', '120');
    fill('#food-carb', '0');
    fill('#food-fat', '2,6');
    save();

    http.expectNone({ method: 'POST', url: URL });
    expect(el.querySelector('.nutrition-err')?.textContent?.trim()).toBe(PARTIAL_NUTRITION);
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe(FIX_FIELDS);

    fill('#food-protein', '22,5');
    expect(el.querySelector('.nutrition-err')).toBeNull();
  });

  // @BR-f04-thu-vien-thuc-pham-006: lỗi 400 của API gắn vào đúng ô/khối theo code, chữ là title của server
  it('puts the server message under the field or the nutrition block named by the error code', async () => {
    const { el, http, render, save, fillValid } = await created();
    fillValid();
    save();
    http.expectOne({ method: 'POST', url: URL })
      .flush({ code: 'food.name_too_long', title: 'Tên dài quá.' }, { status: 400, statusText: 'Bad Request' });
    await render();
    expect(el.querySelector('#food-name')!.closest('.field')!.querySelector('.field-err')?.textContent?.trim()).toBe('Tên dài quá.');
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe(FIX_FIELDS);

    save();
    http.expectOne({ method: 'POST', url: URL })
      .flush({ code: 'food.nutrition_negative', title: 'Số âm.' }, { status: 400, statusText: 'Bad Request' });
    await render();
    expect(el.querySelector('.nutrition-err')?.textContent?.trim()).toBe('Số âm.');
  });

  // @BR-f04-thu-vien-thuc-pham-002: trùng thực phẩm đang ẩn → gợi ý bỏ ẩn thực phẩm đó
  it('offers to unhide the hidden duplicate and returns to the library after unhiding', async () => {
    const { el, http, render, save, fillValid, button, navigate } = await created();
    fillValid();
    save();
    http.expectOne({ method: 'POST', url: URL }).flush(
      { code: 'food.duplicate', title: 'Đã có thực phẩm cùng tên.', hiddenFoodId: 'h1' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent).toContain('Đã có thực phẩm cùng tên. Thực phẩm đó đang ẩn.');
    button('Bỏ ẩn thực phẩm đó')!.click();
    http.expectOne({ method: 'POST', url: `${URL}/h1/unhide` }).flush(detail({ id: 'h1', name: 'Tôm' }));
    await render();

    expect(navigate).toHaveBeenCalledWith('/thu-vien/thuc-pham');
  });

  // @BR-f04-thu-vien-thuc-pham-002
  it('shows the duplicate message without an unhide action when the duplicate is visible', async () => {
    const { el, http, render, save, fillValid, button } = await created();
    fillValid();
    save();
    http.expectOne({ method: 'POST', url: URL }).flush(
      { code: 'food.duplicate', title: 'Đã có thực phẩm cùng tên.' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã có thực phẩm cùng tên.');
    expect(button('Bỏ ẩn thực phẩm đó')).toBeUndefined();
  });

  // @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-014: sửa số liệu, giữ tên, gửi kèm version
  it('loads the food into the form and saves it with its version', async () => {
    const { el, http, render, fill, value, save, navigate } = await edited();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Sửa thực phẩm');
    expect(value('#food-name')).toBe('Ức gà (cân sống)');
    expect(value('#food-group')).toBe('Protein');
    expect(value('#food-unit')).toBe('Gram');
    expect(value('#food-kcal')).toBe('120');
    expect(value('#food-carb')).toBe('0');
    expect(value('#food-fat')).toBe('2,6');
    expect(value('#food-protein')).toBe('22,5');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng trên 100g');
    expect(el.querySelector('a.cancel')?.getAttribute('href')).toBe('/thu-vien/thuc-pham');

    fill('#food-protein', '23');
    save();
    const req = http.expectOne({ method: 'PUT', url: `${URL}/f4` });
    expect(req.request.body).toEqual({
      name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 23, version: 'AAAAAAAAB9E=',
    });
    req.flush(detail({ protein: 23, version: 'AAAAAAAAB9I=' }));
    await render();

    expect(navigate).toHaveBeenCalledWith('/thu-vien/thuc-pham');
  });

  // @BR-f04-thu-vien-thuc-pham-014
  it('reports a version conflict and reloads the latest food on "Tải lại"', async () => {
    const { el, http, render, fill, value, save, button } = await edited();
    fill('#food-kcal', '125');
    save();
    http.expectOne({ method: 'PUT', url: `${URL}/f4` }).flush(
      { code: 'food.version_conflict', title: VERSION_CONFLICT }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent).toContain('Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.');
    button('Tải lại')!.click();
    http.expectOne(`${URL}/f4`).flush(detail({ kcal: 130, version: 'AAAAAAAAB9I=' }));
    await render();

    expect(value('#food-kcal')).toBe('130');
    expect(el.querySelector('.msg')).toBeNull();
  });

  // @BR-f04-thu-vien-thuc-pham-007
  it('leaves the four boxes empty for a food without nutrition', async () => {
    const s = setup('edit', 'f2');
    s.http.expectOne(`${URL}/f2`).flush(detail({ id: 'f2', name: 'Muối hồng', group: 'Other', kcal: null, carb: null, fat: null, protein: null }));
    await s.render();

    expect(['#food-kcal', '#food-carb', '#food-fat', '#food-protein'].map(s.value)).toEqual(['', '', '', '']);
  });

  it('shows a load error instead of the form when the food cannot be loaded', async () => {
    const { el, http, render } = setup('edit', 'zz');
    http.expectOne(`${URL}/zz`).flush({ code: 'food.not_found', title: 'Không tìm thấy thực phẩm.' }, { status: 404, statusText: 'Not Found' });
    await render();

    expect(el.querySelector('form')).toBeNull();
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Không tải được thực phẩm. Vui lòng tải lại trang.');
  });
});
