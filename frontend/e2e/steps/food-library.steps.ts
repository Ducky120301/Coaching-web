import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/** Nhãn trong feature → tên enum của API (BR-f04-thu-vien-thuc-pham-003, 004). */
const GROUPS: Record<string, string> = {
  'Đạm': 'Protein', 'Tinh bột': 'Carb', 'Chất béo': 'Fat', 'Trái cây': 'Fruit', 'Rau': 'Vegetable', 'Khác': 'Other',
};
const UNITS: Record<string, string> = { gram: 'Gram', 'quả': 'Piece', scoop: 'Scoop', 'muỗng': 'Spoon', 'thìa': 'Teaspoon' };

function enumOf(map: Record<string, string>, label: string): string {
  const value = map[label];
  if (!value) throw new Error(`Không có "${label}" trong danh sách cố định`);
  return value;
}

/**
 * DB của compose giữ dữ liệu giữa các lần chạy và có 95 thực phẩm nạp sẵn ("Ức gà…", "Chuối…", "Khoai lang…")
 * → mỗi tên viết trong feature được gắn một hậu tố cố định trong scenario để không bị chặn trùng (BR-f04-thu-vien-thuc-pham-002).
 */
function suffix(world: E2EWorld): string {
  world.foodSuffix ||= ` e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
  return world.foodSuffix;
}

function realName(world: E2EWorld, written: string): string {
  return `${written}${suffix(world)}`;
}

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Tạo thực phẩm qua API (dữ liệu có sẵn của Given). */
async function createFood(world: E2EWorld, name: string, group: string, unit: string): Promise<void> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/foods`, {
    headers: await authHeaders(world),
    data: { name, group: enumOf(GROUPS, group), unit: enumOf(UNITS, unit) },
  });
  expect(res.status()).toBe(201);
}

/** Mở Thư viện thực phẩm, gõ từ khoá rồi Enter (ô tìm khung AdThuVien tìm khi gõ xong bấm Enter). */
async function searchLibrary(world: E2EWorld, keyword: string): Promise<void> {
  await world.page.goto(`${ADMIN_URL}/thu-vien/thuc-pham`);
  await expect(world.page.getByRole('heading', { level: 1, name: 'Thư viện thực phẩm' })).toBeVisible();
  const box = world.page.getByLabel('Tìm thực phẩm', { exact: true });
  await box.fill(keyword);
  await box.press('Enter');
}

/** Dòng bảng có đúng tên thực phẩm (rowheader, khớp nguyên văn) — không đếm cả bảng vì có món nạp sẵn. */
function libraryRow(world: E2EWorld, name: string) {
  return world.page.locator('tbody tr').filter({ has: world.page.getByRole('rowheader', { name, exact: true }) });
}

// @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-010
Given('thư viện có thực phẩm {string} nhóm {string} tính theo {string}',
  async function (this: E2EWorld, name: string, group: string, unit: string) {
    await createFood(this, realName(this, name), group, unit);
  });

// @BR-f04-thu-vien-thuc-pham-002
When('coach thêm thực phẩm {string} nhóm {string} tính theo {string}',
  async function (this: E2EWorld, name: string, group: string, unit: string) {
    await this.page.goto(`${ADMIN_URL}/thu-vien/thuc-pham`);
    await this.page.getByRole('link', { name: 'Thêm thực phẩm' }).click();
    await expect(this.page.getByRole('heading', { level: 1, name: 'Thêm thực phẩm' })).toBeVisible();
    await this.page.getByLabel('Tên thực phẩm').fill(realName(this, name));
    await this.page.getByRole('combobox', { name: 'Nhóm', exact: true }).selectOption({ label: group });
    await this.page.getByLabel('Đơn vị tính').selectOption({ label: unit });
    await this.page.getByRole('button', { name: 'Lưu thực phẩm' }).click();
    await expect(this.page).toHaveURL(/\/thu-vien\/thuc-pham$/);
  });

// @BR-f04-thu-vien-thuc-pham-002 — tìm bằng hậu tố của scenario để hai món hiện cùng lúc, kiểm từng dòng
Then('thư viện có cả {string} và {string}', async function (this: E2EWorld, name1: string, name2: string) {
  await searchLibrary(this, suffix(this).trim());
  await expect(libraryRow(this, realName(this, name1))).toHaveCount(1);
  await expect(libraryRow(this, realName(this, name2))).toHaveCount(1);
});

// @BR-f04-thu-vien-thuc-pham-010 — tìm ở server (bỏ dấu, không phân biệt hoa/thường, một phần tên)
When('coach tìm thực phẩm với từ khoá {string}', async function (this: E2EWorld, keyword: string) {
  await searchLibrary(this, keyword);
});

// @BR-f04-thu-vien-thuc-pham-010
Then('kết quả tìm có thực phẩm {string}', async function (this: E2EWorld, name: string) {
  await expect(this.page.getByRole('rowheader', { name: realName(this, name), exact: true })).toBeVisible();
});
