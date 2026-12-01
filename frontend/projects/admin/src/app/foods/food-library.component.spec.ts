import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { FoodLibraryComponent } from './food-library.component';
import { FoodDetail, FoodListItem } from './food.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/admin/foods';

const ROWS: FoodListItem[] = [
  { id: 'f1', name: 'Chuối (bỏ vỏ)', group: 'Fruit', unit: 'Gram', kcal: 89, carb: 22.84, fat: 0.33, protein: 1.09, isHidden: false },
  { id: 'f2', name: 'Muối hồng', group: 'Other', unit: 'Gram', kcal: null, carb: null, fat: null, protein: null, isHidden: false },
  { id: 'f3', name: 'Trứng gà (quả lớn ~50g)', group: 'Protein', unit: 'Piece', kcal: 72, carb: 0.4, fat: 4.8, protein: 6.3, isHidden: false },
  { id: 'f4', name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 22.5, isHidden: false },
];
const TOM: FoodListItem = { id: 'h1', name: 'Tôm', group: 'Protein', unit: 'Gram', kcal: 99, carb: 0.2, fat: 0.3, protein: 24, isHidden: true };

const detail = (row: FoodListItem, overrides: Partial<FoodDetail> = {}): FoodDetail => ({ ...row, version: 'AAAAAAAAB9E=', ...overrides });
const noParams = (r: { url: string; params: { keys(): string[] } }) => r.url === URL && r.params.keys().length === 0;

describe('FoodLibraryComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  function mount() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(FoodLibraryComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const chip = (label: string) =>
      [...el.querySelectorAll('button.chip')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement;
    const row = (name: string) =>
      [...el.querySelectorAll('tbody tr')].find((tr) => tr.querySelector('th .name')?.textContent?.trim() === name) as HTMLTableRowElement | undefined;
    const rowButton = (name: string, label: string) =>
      [...row(name)!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
    const chips = () => [...el.querySelectorAll('[role=tablist] button')].map((b) => b.textContent?.trim());
    return { fixture, el, http: TestBed.inject(HttpTestingController), render, chip, row, rowButton, chips };
  }

  /** Danh sách mặc định (không lọc, không ẩn). */
  async function setup(rows: FoodListItem[] = ROWS) {
    const m = mount();
    m.http.expectOne(noParams).flush(rows);
    await m.render();
    return m;
  }

  // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-007
  it('shows the title, group chips with counts, and the full table with basis and 1-decimal nutrition', async () => {
    const { el, chips, row } = await setup();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Thư viện thực phẩm');
    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('4 thực phẩm.');
    expect(chips()).toEqual(['Tất cả (4)', 'Đạm (2)', 'Tinh bột (0)', 'Chất béo (0)', 'Trái cây (1)', 'Rau (0)', 'Khác (1)', 'Đã ẩn']);
    expect(el.querySelector('[role=tab][aria-selected=true]')?.textContent?.trim()).toBe('Tất cả (4)');
    expect(el.querySelector('label[for=q]')?.textContent?.trim()).toBe('Tìm thực phẩm');
    expect((el.querySelector('#q') as HTMLInputElement).placeholder).toBe('Tìm theo tên thực phẩm, gõ xong bấm Enter');
    expect(el.querySelector('a.create')?.textContent?.trim()).toBe('Thêm thực phẩm');
    expect(el.querySelector('a.create')?.getAttribute('href')).toBe('/thu-vien/thuc-pham/moi');

    expect([...el.querySelectorAll('thead th')].map((th) => th.textContent?.trim()))
      .toEqual(['Thực phẩm', 'Nhóm', 'Tính trên', 'kcal', 'Carb', 'Fat', 'Pro', 'Thao tác']);
    const cells = (name: string) => [...row(name)!.querySelectorAll('th, td')].slice(0, 7).map((c) => c.textContent?.trim());
    expect(cells('Chuối (bỏ vỏ)')).toEqual(['Chuối (bỏ vỏ)', 'Trái cây', '100g', '89,0', '22,8', '0,3', '1,1']);
    expect(cells('Muối hồng')).toEqual(['Muối hồng', 'Khác', '100g', '—', '—', '—', '—']);
    expect(cells('Trứng gà (quả lớn ~50g)')).toEqual(['Trứng gà (quả lớn ~50g)', 'Đạm', '1 quả', '72,0', '0,4', '4,8', '6,3']);
    expect(cells('Ức gà (cân sống)')).toEqual(['Ức gà (cân sống)', 'Đạm', '100g', '120,0', '0,0', '2,6', '22,5']);

    const actions = row('Ức gà (cân sống)')!.querySelector('.row-actions')!;
    expect([...actions.querySelectorAll('a, button')].map((a) => a.textContent?.trim())).toEqual(['Sửa', 'Ẩn', 'Xoá']);
    expect(actions.querySelector('a')?.getAttribute('href')).toBe('/thu-vien/thuc-pham/f4/sua');
    expect(el.querySelector('tbody dbx-status-badge')).toBeNull();
  });

  // @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011 @BR-f04-thu-vien-thuc-pham-008
  it('combines group and keyword on the server and lists hidden foods only under "Đã ẩn"', async () => {
    const { el, http, render, chip } = await setup();

    chip('Đạm (2)').click();
    http.expectOne((r) => r.url === URL && r.params.get('group') === 'Protein' && !r.params.has('hidden') && !r.params.has('q'))
      .flush([ROWS[2], ROWS[3]]);
    await render();
    expect(chip('Đạm (2)').getAttribute('aria-selected')).toBe('true');
    expect(chip('Đạm (2)').classList.contains('on')).toBe(true);

    const q = el.querySelector('#q') as HTMLInputElement;
    q.value = 'uc ga';
    q.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    http.expectOne((r) => r.url === URL && r.params.get('q') === 'uc ga' && r.params.get('group') === 'Protein').flush([ROWS[3]]);
    await render();
    expect(el.querySelectorAll('tbody tr')).toHaveLength(1);
    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('4 thực phẩm. Đang hiện 1 thực phẩm.');

    q.dispatchEvent(new Event('change'));
    http.expectNone((r) => r.url === URL);

    chip('Đã ẩn').click();
    http.expectOne((r) => r.url === URL && r.params.get('hidden') === 'true' && !r.params.has('group') && r.params.get('q') === 'uc ga')
      .flush([]);
    await render();
    expect(el.querySelector('table')).toBeNull();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Không tìm thấy thực phẩm phù hợp.');
  });

  // @BR-f04-thu-vien-thuc-pham-005
  it('fills the counts even when a chip is picked before the initial list resolves', async () => {
    const { el, http, render, chip, chips } = mount();
    const initial = http.expectOne(noParams); // chưa trả về (expectOne đã lấy nó khỏi danh sách chờ)

    chip('Đạm (0)').click();
    http.expectOne((r) => r.url === URL && r.params.get('group') === 'Protein').flush([ROWS[2], ROWS[3]]);
    await render();

    http.expectOne(noParams).flush(ROWS); // yêu cầu đếm riêng
    initial.flush(ROWS); // kết quả cũ bị bỏ qua
    await render();

    expect(chips()).toEqual(['Tất cả (4)', 'Đạm (2)', 'Tinh bột (0)', 'Chất béo (0)', 'Trái cây (1)', 'Rau (0)', 'Khác (1)', 'Đã ẩn']);
    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('4 thực phẩm. Đang hiện 2 thực phẩm.');
  });

  // @BR-f04-thu-vien-thuc-pham-008
  it('hides a food: it leaves the default list and the counts', async () => {
    const { el, http, render, rowButton, chips, row } = await setup();

    rowButton('Ức gà (cân sống)', 'Ẩn')!.click();
    http.expectOne({ method: 'POST', url: `${URL}/f4/hide` }).flush(detail(ROWS[3], { isHidden: true }));
    await settle();
    http.expectOne(noParams).flush([ROWS[0], ROWS[1], ROWS[2]]);
    await render();

    expect(row('Ức gà (cân sống)')).toBeUndefined();
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã ẩn thực phẩm "Ức gà (cân sống)". Xem lại ở mục Đã ẩn.');
    expect(el.querySelector('.msg')?.classList.contains('ok')).toBe(true);
    expect(chips()[0]).toBe('Tất cả (3)');
    expect(chips()[1]).toBe('Đạm (1)');
  });

  // @BR-f04-thu-vien-thuc-pham-008
  it('shows hidden foods with an "Đã ẩn" label and brings one back with "Bỏ ẩn"', async () => {
    const { el, http, render, chip, row, rowButton, chips } = await setup();

    chip('Đã ẩn').click();
    http.expectOne((r) => r.url === URL && r.params.keys().length === 1 && r.params.get('hidden') === 'true').flush([TOM]);
    await render();
    expect(row('Tôm')!.querySelector('th dbx-status-badge')?.textContent?.trim()).toBe('Đã ẩn');
    expect(rowButton('Tôm', 'Bỏ ẩn')).toBeDefined();
    expect(rowButton('Tôm', 'Ẩn')).toBeUndefined();

    rowButton('Tôm', 'Bỏ ẩn')!.click();
    http.expectOne({ method: 'POST', url: `${URL}/h1/unhide` }).flush(detail(TOM, { isHidden: false }));
    await settle();
    http.expectOne((r) => r.url === URL && r.params.get('hidden') === 'true').flush([]);
    http.expectOne(noParams).flush([...ROWS, { ...TOM, isHidden: false }]);
    await render();

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã bỏ ẩn thực phẩm "Tôm".');
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có thực phẩm nào đang ẩn.');
    expect(chips()[0]).toBe('Tất cả (5)');
  });

  // @BR-f04-thu-vien-thuc-pham-009
  it('deletes a food after confirmation', async () => {
    const { el, http, render, rowButton, row } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    rowButton('Muối hồng', 'Xoá')!.click();
    expect(confirm).toHaveBeenCalledWith('Xoá thực phẩm "Muối hồng" khỏi thư viện? Không hoàn tác được.');
    http.expectOne({ method: 'DELETE', url: `${URL}/f2` }).flush(null, { status: 204, statusText: 'No Content' });
    await settle();
    http.expectOne(noParams).flush([ROWS[0], ROWS[2], ROWS[3]]);
    await render();

    expect(row('Muối hồng')).toBeUndefined();
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã xoá thực phẩm "Muối hồng".');
    expect(el.querySelector('.msg')?.classList.contains('ok')).toBe(true);
  });

  // @BR-f04-thu-vien-thuc-pham-009: huỷ xác nhận → không gọi API; 409 food.in_use → câu của server (gợi ý ẩn)
  it('keeps the food when deletion is cancelled or refused because it is in use', async () => {
    const { el, http, render, rowButton } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);

    rowButton('Ức gà (cân sống)', 'Xoá')!.click();
    http.expectNone({ method: 'DELETE', url: `${URL}/f4` });

    confirm.mockReturnValue(true);
    rowButton('Ức gà (cân sống)', 'Xoá')!.click();
    http.expectOne({ method: 'DELETE', url: `${URL}/f4` })
      .flush({ code: 'food.in_use', title: 'Thực phẩm đang có trong thực đơn, chỉ ẩn được.' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Thực phẩm đang có trong thực đơn, chỉ ẩn được.');
    expect(el.querySelector('.msg')?.classList.contains('ok')).toBe(false);
    expect(el.querySelectorAll('tbody tr')).toHaveLength(4);
  });

  it('invites the coach to add the first food when the library is empty', async () => {
    const { el } = await setup([]);

    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('0 thực phẩm.');
    expect(el.querySelector('table')).toBeNull();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có thực phẩm nào trong thư viện. Bấm Thêm thực phẩm để thêm thực phẩm đầu tiên.');
  });

  it('shows an error line when the library cannot be loaded', async () => {
    const { el, http, render } = mount();
    http.expectOne(noParams).flush('boom', { status: 500, statusText: 'Server Error' });
    await render();

    expect(el.querySelector('[role=alert]')?.textContent?.trim()).toBe('Không tải được thư viện thực phẩm. Vui lòng tải lại trang.');
  });
});
