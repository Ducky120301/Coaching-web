import { Given, Then, When } from '@cucumber/cucumber';
import type { Locator, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

type GroupCode = 'Protein' | 'Carb' | 'Fat' | 'Fruit' | 'Vegetable' | 'Other';
type UnitCode = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';
type MacroKey = 'kcal' | 'carb' | 'fat' | 'protein';
type Macro = Record<MacroKey, number>;

interface FoodSpec { group: GroupCode; unit: UnitCode; per: Macro | null; }
interface ApiItem { id: string; foodId: string; originalItemId: string | null; name: string; quantity: number; per: Macro | null; amounts: Macro; differsFromOriginal: boolean; }
interface ApiMeal { id: string; originalMealId: string | null; name: string; startTime: string | null; endTime: string | null; totals: Macro; differsFromOriginal: boolean; items: ApiItem[]; }
interface ApiMenu { meals: ApiMeal[]; totals: Macro; }
interface ApiPhase {
  id: string; name: string; startDate: string; weeks: number; sessionsPerWeek: number; goal: string | null; scheduleNote: string | null;
  version: string; menu: ApiMenu; originalMenu: ApiMenu | null;
}
interface ItemBody { id: string | null; originalItemId: string | null; foodId: string; quantity: number; }
interface MealBody { id: string | null; originalMealId: string | null; name: string; startTime: string | null; endTime: string | null; items: ItemBody[]; }
interface MenuState {
  /** Tên viết trong feature → thực phẩm thật (tên có hậu tố) trong thư viện. */
  foods: Record<string, { id: string; name: string; spec: FoodSpec }>;
  /** "Về thực đơn gốc" bị tắt khi coach định bấm (BR-027 — chưa có gốc). */
  restoreDisabled: boolean;
  /** Thực đơn lúc Given xong (để so "giữ nguyên"). */
  before: ApiMenu | null;
  /** Lượng macro chính của món cũ trước khi đổi (BR-019). */
  swapped: { from: string; macro: MacroKey; amount: number } | null;
}

const re = (pattern: string) => new RegExp(`^${pattern}$`);
const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
/** "0,04" / "46,68" / "22,5" của feature → số. */
const num = (text: string) => Number(text.replace(',', '.'));
/** Số liệu thư viện tối đa 2 chữ số thập phân (BR-f04-thu-vien-thuc-pham-006). */
const two = (n: number) => Math.round(n * 100) / 100;

const GROUPS: Record<string, GroupCode> = {
  'Đạm': 'Protein', 'Tinh bột': 'Carb', 'Chất béo': 'Fat', 'Trái cây': 'Fruit', 'Rau': 'Vegetable', 'Khác': 'Other',
};
const UNITS: Record<string, UnitCode> = { gram: 'Gram', 'quả': 'Piece', scoop: 'Scoop', 'muỗng': 'Spoon', 'thìa': 'Teaspoon' };
const MACRO: Record<string, MacroKey> = { Carb: 'carb', Fat: 'fat', Protein: 'protein' };
const MAIN: Record<GroupCode, MacroKey | null> = { Protein: 'protein', Carb: 'carb', Fruit: 'carb', Vegetable: 'carb', Fat: 'fat', Other: null };

const m4 = (kcal: number, carb: number, fat: number, protein: number): Macro => ({ kcal, carb, fat, protein });
/** Số liệu mặc định (trong 100g / 1 đơn vị) của thực phẩm viết trong feature — cùng bộ ví dụ spec (Ức gà Protein 23, Cơm trắng 130 kcal, Trứng gà 6,3/quả). */
const DEFAULT_FOODS: Record<string, FoodSpec> = {
  'Ức gà': { group: 'Protein', unit: 'Gram', per: m4(120, 0, 2.6, 23) },
  'Cá trắng': { group: 'Protein', unit: 'Gram', per: m4(90, 0, 1, 20) },
  'Trứng gà': { group: 'Protein', unit: 'Piece', per: m4(72, 0.4, 4.8, 6.3) },
  'Cơm trắng': { group: 'Carb', unit: 'Gram', per: m4(130, 28.7, 0.3, 2.7) },
  'Khoai lang': { group: 'Carb', unit: 'Gram', per: m4(86, 20.1, 0.1, 1.6) },
  'Chuối (bỏ vỏ)': { group: 'Fruit', unit: 'Gram', per: m4(89, 22.8, 0.3, 1.1) },
  'Táo': { group: 'Fruit', unit: 'Gram', per: m4(52, 13.8, 0.2, 0.3) },
  'Dầu ô liu': { group: 'Fat', unit: 'Gram', per: m4(884, 0, 100, 0) },
  'Bơ': { group: 'Fat', unit: 'Gram', per: m4(160, 8.5, 14.7, 2) },
  'Hạnh nhân': { group: 'Fat', unit: 'Gram', per: m4(579, 21.6, 49.9, 21.2) },
  'Cải bó xôi': { group: 'Vegetable', unit: 'Gram', per: m4(23, 3.6, 0.4, 2.9) },
  'Bông cải': { group: 'Vegetable', unit: 'Gram', per: m4(34, 7, 0.4, 2.8) },
  'Muối hồng': { group: 'Other', unit: 'Gram', per: null },
  'Bột quế': { group: 'Other', unit: 'Gram', per: m4(247, 80.6, 1.2, 4) },
};

const states = new WeakMap<E2EWorld, MenuState>();
function state(world: E2EWorld): MenuState {
  let s = states.get(world);
  if (!s) {
    s = { foods: {}, restoreDisabled: false, before: null, swapped: null };
    states.set(world, s);
  }
  return s;
}

/** Hậu tố chung của scenario (cùng cơ chế F04) — DB compose có thực phẩm nạp sẵn "Ức gà…" và dữ liệu lần chạy trước. */
function realName(world: E2EWorld, written: string): string {
  world.foodSuffix ||= ` e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
  return `${written}${world.foodSuffix}`;
}

/** "Cải bó xôi (Carb 0,3 trong 100g)" → tên "Cải bó xôi" + Carb 0,3 ghi đè số liệu mặc định. */
function parseWritten(text: string): { name: string; override: Partial<Macro> } {
  const m = /^(.*) \((Carb|Fat|Protein) ([\d,]+) trong 100g\)$/.exec(text);
  return m ? { name: m[1], override: { [MACRO[m[2]]]: num(m[3]) } } : { name: text, override: {} };
}

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

function todayVn(): string {
  return new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
}

/** Thực phẩm của scenario (tạo một lần qua POST /api/admin/foods); `written` có thể kèm "(Carb 0,3 trong 100g)". */
async function food(world: E2EWorld, written: string, patch: Partial<FoodSpec> & { override?: Partial<Macro> } = {}) {
  const { name, override } = parseWritten(written);
  const s = state(world);
  if (s.foods[name]) return s.foods[name];
  const base = DEFAULT_FOODS[name] ?? { group: patch.group ?? 'Protein', unit: patch.unit ?? 'Gram', per: m4(100, 0, 0, 20) };
  const spec: FoodSpec = {
    group: patch.group ?? base.group, unit: patch.unit ?? base.unit,
    per: base.per && { ...base.per, ...override, ...patch.override },
  };
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/foods`, {
    headers: await authHeaders(world),
    data: { name: realName(world, name), group: spec.group, unit: spec.unit, ...(spec.per ?? { kcal: null, carb: null, fat: null, protein: null }) },
  });
  expect(res.status()).toBe(201);
  s.foods[name] = { id: ((await res.json()) as { id: string }).id, name: realName(world, name), spec };
  return s.foods[name];
}

const toBody = (menu: ApiMenu): MealBody[] => menu.meals.map((m) => ({
  id: m.id, originalMealId: m.originalMealId, name: m.name, startTime: m.startTime?.slice(0, 5) ?? null, endTime: m.endTime?.slice(0, 5) ?? null,
  items: m.items.map((i) => ({ id: i.id, originalItemId: i.originalItemId, foodId: i.foodId, quantity: i.quantity })),
}));

async function readPhase(world: E2EWorld): Promise<ApiPhase> {
  const res = await world.page.request.get(`${ADMIN_URL}/api/admin/phases/${world.plan!.phaseId}`, { headers: await authHeaders(world) });
  expect(res.ok()).toBe(true);
  return (await res.json()) as ApiPhase;
}

/** PUT phase (dữ liệu có sẵn của Given): giữ thông tin, không buổi, thực đơn theo `change`. */
async function putMenu(world: E2EWorld, change: (meals: MealBody[], phase: ApiPhase) => MealBody[], pin = false): Promise<ApiPhase> {
  const p = await readPhase(world);
  const res = await world.page.request.put(`${ADMIN_URL}/api/admin/phases/${p.id}`, {
    headers: await authHeaders(world),
    data: {
      name: p.name, startDate: p.startDate, weeks: p.weeks, sessionsPerWeek: p.sessionsPerWeek, goal: p.goal, scheduleNote: p.scheduleNote,
      sessions: [], version: p.version, meals: change(toBody(p.menu), p), pinOriginalMenu: pin,
    },
  });
  expect(res.status()).toBe(200);
  return (await res.json()) as ApiPhase;
}

/** Học viên mới (email duy nhất) + phase nháp, rồi lưu thực đơn `meals`; `pin` = chốt luôn làm thực đơn gốc. */
async function givenMenu(world: E2EWorld, fullName: string, phaseName: string, meals: MealBody[], pin = false): Promise<ApiPhase> {
  const headers = await authHeaders(world);
  const student = await world.page.request.post(`${ADMIN_URL}/api/admin/students`, {
    headers, data: { fullName, email: `quan.pham+${unique()}@example.com` },
  });
  expect(student.status()).toBe(201);
  const { id: studentId } = (await student.json()) as { id: string };
  const info = { name: phaseName, startDate: todayVn(), weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  world.plan = { studentId, phaseId: ((await created.json()) as ApiPhase).id, phaseName };
  const saved = await putMenu(world, () => meals, pin);
  state(world).before = saved.menu;
  return saved;
}

const meal = (name: string, items: ItemBody[] = []): MealBody => ({ id: null, originalMealId: null, name, startTime: null, endTime: null, items });
const item = (foodId: string, quantity: number): ItemBody => ({ id: null, originalItemId: null, foodId, quantity });

/** Mở Soạn phase của scenario, sang tab "Dinh dưỡng" (chờ thư viện thực phẩm về để select có đủ option). */
async function openNutrition(world: E2EWorld): Promise<Page> {
  const { studentId, phaseId, phaseName } = world.plan!;
  const page = world.page;
  const foodsLoaded = page.waitForResponse((r) => r.request().method() === 'GET' && new URL(r.url()).pathname === '/api/admin/foods');
  await page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an/${phaseId}`);
  await foodsLoaded;
  await expect(page.getByRole('heading', { level: 1, name: `Soạn ${phaseName}`, exact: true })).toBeVisible();
  const tab = page.getByRole('tab', { name: 'Dinh dưỡng', exact: true });
  await tab.click();
  await expect(tab).toHaveAttribute('aria-selected', 'true');
  return page;
}

/** Bấm "Lưu nháp" và chờ PUT phase trả 200. */
async function saveDraft(world: E2EWorld): Promise<void> {
  const path = `/api/admin/phases/${world.plan!.phaseId}`;
  const [res] = await Promise.all([
    world.page.waitForResponse((r) => r.request().method() === 'PUT' && new URL(r.url()).pathname === path),
    world.page.getByRole('button', { name: 'Lưu nháp', exact: true }).click(),
  ]);
  expect(res.status()).toBe(200);
}

const mealBody = (page: Page, mealName: string): Locator => page.locator(`[data-testid="meal-row"][data-meal-name="${mealName}"]`);
const itemRow = (page: Page, realFoodName: string): Locator => page.locator(`[data-testid="item-row"][data-food-name="${realFoodName}"]`);
const restoreButton = (page: Page) => page.getByRole('button', { name: 'Về thực đơn gốc', exact: true });

/** Đổi món trên UI: chọn thực phẩm mới trong select của dòng món cũ (option value = id thực phẩm). */
async function swapInUi(world: E2EWorld, fromWritten: string, toWritten: string): Promise<void> {
  const from = state(world).foods[parseWritten(fromWritten).name];
  const to = await food(world, toWritten);
  const page = await openNutrition(world);
  const row = itemRow(page, from.name);
  await expect(row).toHaveCount(1);
  await row.getByTestId('item-food').selectOption(to.id);
  await expect(itemRow(page, to.name)).toHaveCount(1);
}

// @BR-f05b-thuc-don-chi-tieu-018 (Given dùng chung với @api của Task 1 — bản CucumberJS)
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, mealName: string) {
    await givenMenu(this, fullName, phaseName, [meal(mealName)]);
  });

// @BR-f05b-thuc-don-chi-tieu-018: thêm 3 món qua "+ Chất béo", chọn thực phẩm có Fat 4 trong 100g, lượng 1 gram → 0,04g Fat mỗi món
When(re('coach thêm vào bữa "([^"]*)" ba món, mỗi món có ([\\d,]+)g Fat'), async function (this: E2EWorld, mealName: string, fat: string) {
  const f = await food(this, 'Dầu mè', { group: 'Fat', unit: 'Gram', override: { kcal: two(num(fat) * 900), carb: 0, fat: two(num(fat) * 100), protein: 0 } });
  const page = await openNutrition(this);
  const body = mealBody(page, mealName);
  for (let n = 0; n < 3; n++) {
    await body.getByRole('button', { name: '+ Chất béo', exact: true }).click();
    const row = body.getByTestId('item-row').nth(n);
    await row.getByTestId('item-food').selectOption(f.id);
    await expect(row).toHaveAttribute('data-food-name', f.name);
    await row.getByTestId('item-quantity').fill('1');
  }
  await expect(body.getByTestId('item-row')).toHaveCount(3);
  await saveDraft(this);
});

// @BR-f05b-thuc-don-chi-tieu-018: trình bày làm tròn 1 chữ số; API trả số chưa làm tròn (0,12)
Then(re('coach thấy mỗi món có Fat ([\\d,]+)g và bữa "([^"]*)" có tổng Fat ([\\d,]+)g'),
  async function (this: E2EWorld, itemFat: string, mealName: string, mealFat: string) {
    const body = mealBody(this.page, mealName);
    await expect(body.getByTestId('item-fat')).toHaveText([itemFat, itemFat, itemFat]);
    await expect(body.getByTestId('meal-total-fat')).toHaveText(mealFat);
    const saved = (await readPhase(this)).menu.meals.find((m) => m.name === mealName)!;
    expect(saved.totals.fat).toBeCloseTo(0.12, 9);
  });

// @BR-f05b-thuc-don-chi-tieu-019
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với món "([^"]*)" nhóm "([^"]*)" tính theo gram trong bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, group: string, mealName: string) {
    const f = await food(this, written, { group: GROUPS[group], unit: 'Gram' });
    expect(f.spec.group).toBe(GROUPS[group]);
    await givenMenu(this, fullName, phaseName, [meal(mealName, [item(f.id, 200)])]);
  });

// @BR-f05b-thuc-don-chi-tieu-019 @BR-f05b-thuc-don-chi-tieu-020
When(re('coach đổi món "([^"]*)" sang "([^"]*)" cùng nhóm "([^"]*)"'), async function (this: E2EWorld, from: string, to: string, group: string) {
  const old = state(this).foods[from];
  const macro = MAIN[GROUPS[group]]!;
  const target = await food(this, to, { group: GROUPS[group], unit: 'Gram' });
  expect(target.spec.group).toBe(GROUPS[group]);
  state(this).swapped = { from, macro, amount: (old.spec.per![macro] * 200) / 100 };
  await swapInUi(this, from, to);
  await saveDraft(this);
});

// @BR-f05b-thuc-don-chi-tieu-019: lượng mới (gram nguyên) cho cùng lượng macro chính, sai lệch chỉ do làm tròn tới 1 gram (BR-021)
Then(re('lượng "([^"]*)" được tự tính để có cùng lượng (Carb|Fat|Protein) với món "([^"]*)"'),
  async function (this: E2EWorld, to: string, macroLabel: string, from: string) {
    const { swapped, foods } = state(this);
    const macro = MACRO[macroLabel];
    expect(swapped).toMatchObject({ from, macro });
    const target = foods[to];
    const perMacro = target.spec.per![macro];
    const shown = await itemRow(this.page, target.name).getByTestId('item-quantity').inputValue();
    expect(shown).toMatch(/^\d+$/);
    expect(Math.abs((Number(shown) * perMacro) / 100 - swapped!.amount)).toBeLessThanOrEqual(perMacro / 200 + 1e-9);
    const saved = (await readPhase(this)).menu.meals.flatMap((m) => m.items).find((i) => i.foodId === target.id)!;
    expect(saved.quantity).toBe(Number(shown));
  });

// @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021
Given(re('thư viện có thực phẩm "([^"]*)" nhóm "([^"]*)" tính theo "([^"]*)" với Protein ([\\d,]+)'),
  async function (this: E2EWorld, written: string, group: string, unit: string, protein: string) {
    await food(this, written, { group: GROUPS[group], unit: UNITS[unit], override: { protein: num(protein) } });
  });

// @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021: Protein trong 100g = lượng Protein của món × 100 / lượng
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với món "([^"]*)" (\\d+) gram có ([\\d,]+)g Protein trong bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, quantity: string, protein: string, mealName: string) {
    const f = await food(this, written, { override: { protein: two((num(protein) * 100) / Number(quantity)) } });
    await givenMenu(this, fullName, phaseName, [meal(mealName, [item(f.id, Number(quantity))])]);
  });

// @BR-f05b-thuc-don-chi-tieu-022: lượng cũ "200 gram" / "2 gram" / "1 gram"; tên có thể kèm "(Carb 0,3 trong 100g)"
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với món "([^"]*)" ([\\d,]+) (gram|quả|scoop|muỗng|thìa) trong bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, quantity: string, unit: string, mealName: string) {
    const f = await food(this, written);
    expect(f.spec.unit).toBe(UNITS[unit]);
    await givenMenu(this, fullName, phaseName, [meal(mealName, [item(f.id, num(quantity))])]);
  });

// @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021 @BR-f05b-thuc-don-chi-tieu-022: chỉ đổi trên UI (chưa lưu — BR-022 chưa có lượng)
When(re('coach đổi món "([^"]*)" sang "([^"]*)"'), async function (this: E2EWorld, from: string, to: string) {
  await swapInUi(this, from, to);
});

// @BR-f05b-thuc-don-chi-tieu-020
Then(re('bữa "([^"]*)" có món "([^"]*)" (\\d+) gram với ([\\d,]+)g Protein'),
  async function (this: E2EWorld, mealName: string, written: string, quantity: string, protein: string) {
    const f = state(this).foods[written];
    const row = mealBody(this.page, mealName).locator(`[data-testid="item-row"][data-food-name="${f.name}"]`);
    await expect(row.getByTestId('item-quantity')).toHaveValue(String(quantity)); // Cucumber đổi nhóm (\d+) thành số
    await expect(row.getByTestId('item-protein')).toHaveText(`${protein},0`);
    await saveDraft(this);
    const saved = (await readPhase(this)).menu.meals.find((m) => m.name === mealName)!.items.find((i) => i.foodId === f.id)!;
    expect(saved.quantity).toBe(Number(quantity));
    expect(saved.amounts.protein).toBeCloseTo(num(protein), 9);
  });

// @BR-f05b-thuc-don-chi-tieu-021
Then(re('bữa "([^"]*)" có món "([^"]*)" (\\d+) gram'), async function (this: E2EWorld, mealName: string, written: string, quantity: string) {
  const f = state(this).foods[written];
  const row = mealBody(this.page, mealName).locator(`[data-testid="item-row"][data-food-name="${f.name}"]`);
  await expect(row.getByTestId('item-quantity')).toHaveValue(String(quantity)); // Cucumber đổi nhóm (\d+) thành số
  await saveDraft(this);
  const saved = (await readPhase(this)).menu.meals.find((m) => m.name === mealName)!.items.find((i) => i.foodId === f.id)!;
  expect(saved.quantity).toBe(Number(quantity));
});

// @BR-f05b-thuc-don-chi-tieu-022: ô lượng trống + focus + câu nhắc; "Lưu nháp" chưa gửi được cho tới khi coach nhập lượng
Then(re('lượng của món "([^"]*)" không được tự tính và coach phải tự nhập lượng'), async function (this: E2EWorld, written: string) {
  const f = state(this).foods[parseWritten(written).name];
  const page = this.page;
  const quantity = itemRow(page, f.name).getByTestId('item-quantity');
  await expect(quantity).toHaveValue('');
  await expect(quantity).toBeFocused();
  await expect(itemRow(page, f.name).getByRole('alert')).toHaveText('Nhập lượng cho món mới.');
  await page.getByRole('button', { name: 'Lưu nháp', exact: true }).click();
  await expect(page.getByText('Nhập lượng cho mọi món trong thực đơn trước khi lưu.', { exact: true })).toBeVisible();
  await quantity.fill(f.spec.unit === 'Gram' ? '100' : '1');
  await saveDraft(this);
});

/** Thực đơn chuẩn của các scenario BR-027: Bữa sáng (Trứng gà 2 quả, Hạnh nhân 20 gram), Bữa trưa (Ức gà 200 gram). */
async function standardMenu(world: E2EWorld): Promise<MealBody[]> {
  const trung = await food(world, 'Trứng gà');
  const hanh = await food(world, 'Hạnh nhân');
  const uc = await food(world, 'Ức gà');
  return [meal('Bữa sáng', [item(trung.id, 2), item(hanh.id, 20)]), meal('Bữa trưa', [item(uc.id, 200)])];
}

// @BR-f05b-thuc-don-chi-tieu-027
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" đã chốt thực đơn gốc'), async function (this: E2EWorld, fullName: string, phaseName: string) {
  const saved = await givenMenu(this, fullName, phaseName, await standardMenu(this), true);
  expect(saved.originalMenu?.meals.map((m) => m.name)).toEqual(['Bữa sáng', 'Bữa trưa']);
});

// @BR-f05b-thuc-don-chi-tieu-027
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" chưa chốt thực đơn gốc'), async function (this: E2EWorld, fullName: string, phaseName: string) {
  const saved = await givenMenu(this, fullName, phaseName, await standardMenu(this));
  expect(saved.originalMenu).toBeNull();
});

// @BR-f05b-thuc-don-chi-tieu-027: Ức gà 200 gram, Protein 22,5 trong 100g lúc chốt
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" đã chốt thực đơn gốc có món "([^"]*)" tính theo Protein ([\\d,]+)'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, protein: string) {
    const f = await food(this, written, { override: { protein: num(protein) } });
    await givenMenu(this, fullName, phaseName, [meal('Bữa trưa', [item(f.id, 200)])], true);
  });

// @BR-f05b-thuc-don-chi-tieu-027: thay đổi sau khi chốt (qua API) — đổi món, thêm món, bỏ món, thêm bữa
Given(re('sau khi chốt, coach đã đổi "([^"]*)" sang "([^"]*)", thêm "([^"]*)", bỏ "([^"]*)" và thêm bữa "([^"]*)"'),
  async function (this: E2EWorld, from: string, to: string, added: string, removed: string, newMeal: string) {
    const foods = state(this).foods;
    const target = await food(this, to);
    const extra = await food(this, added);
    const saved = await putMenu(this, (meals) => {
      for (const m of meals) {
        for (const i of m.items) {
          if (i.foodId === foods[from].id) Object.assign(i, { id: null, foodId: target.id, quantity: 230 }); // giữ originalItemId
        }
        m.items = m.items.filter((i) => i.foodId !== foods[removed].id);
      }
      meals[0].items.push(item(extra.id, 100));
      return [...meals, meal(newMeal)];
    });
    expect(saved.menu.meals.flatMap((m) => m.items).some((i) => i.differsFromOriginal)).toBe(true);
    expect(saved.menu.meals.some((m) => m.differsFromOriginal)).toBe(true);
  });

// @BR-f05b-thuc-don-chi-tieu-027 + @BR-f05b-thuc-don-chi-tieu-012 (bản chụp): sửa thư viện, rồi thực đơn có lại "Ức gà" lấy số liệu mới từ thư viện
Given(re('sau khi chốt, thư viện sửa Protein của "([^"]*)" thành ([\\d,]+)'), async function (this: E2EWorld, written: string, protein: string) {
  const f = state(this).foods[written];
  const headers = await authHeaders(this);
  const detail = await this.page.request.get(`${ADMIN_URL}/api/admin/foods/${f.id}`, { headers });
  expect(detail.ok()).toBe(true);
  const d = (await detail.json()) as { name: string; group: string; unit: string; kcal: number; carb: number; fat: number; version: string };
  const updated = await this.page.request.put(`${ADMIN_URL}/api/admin/foods/${f.id}`, {
    headers, data: { name: d.name, group: d.group, unit: d.unit, kcal: d.kcal, carb: d.carb, fat: d.fat, protein: num(protein), version: d.version },
  });
  expect(updated.status()).toBe(200);
  const saved = await putMenu(this, (meals) => meals.map((m) => ({
    // món mới (không id, không gốc) → chụp số liệu mới; lượng khác gốc (+50 gram) để thực đơn khác gốc: diffMenu/OQ-22 chỉ so
    // thực phẩm + lượng, cùng 200 gram thì "giống hệt" và nút "Về thực đơn gốc" bị tắt
    ...m, items: m.items.map((i) => (i.foodId === f.id ? item(f.id, i.quantity + 50) : i)),
  })));
  const again = saved.menu.meals.flatMap((m) => m.items).find((i) => i.foodId === f.id)!;
  expect(again.per?.protein).toBe(num(protein));
});

// @BR-f05b-thuc-don-chi-tieu-027: bấm "Về thực đơn gốc" rồi "Lưu nháp"; nút tắt (chưa có gốc) → ghi nhận, không lưu
When(re('coach đưa thực đơn của phase đó về thực đơn gốc'), async function (this: E2EWorld) {
  const page = await openNutrition(this);
  const restore = restoreButton(page);
  await expect(restore).toBeVisible();
  if (await restore.isDisabled()) {
    state(this).restoreDisabled = true;
    return;
  }
  await restore.click();
  await expect(page.locator('[data-testid="item-row"].differs')).toHaveCount(0);
  await saveDraft(this);
});

// @BR-f05b-thuc-don-chi-tieu-027: thực đơn = bản gốc (bữa, giờ ăn, món, lượng, thứ tự, bản chụp), không còn đánh dấu
Then(re('thực đơn của phase "([^"]*)" giống hệt thực đơn gốc đã chốt và không còn đánh dấu khác gốc'), async function (this: E2EWorld, phaseName: string) {
  const page = this.page;
  await expect(page.locator('[data-testid="item-row"].differs')).toHaveCount(0);
  await expect(page.getByText('Có món bị bỏ so với thực đơn gốc')).toHaveCount(0);
  await expect(restoreButton(page)).toBeDisabled();
  const p = await readPhase(this);
  expect(p.name).toBe(phaseName);
  const shape = (menu: ApiMenu) => menu.meals.map((m) => ({
    name: m.name, startTime: m.startTime, endTime: m.endTime,
    items: m.items.map((i) => ({ foodId: i.foodId, name: i.name, quantity: i.quantity, per: i.per })),
  }));
  expect(shape(p.menu)).toEqual(shape(p.originalMenu!));
  expect(p.menu.meals.some((m) => m.differsFromOriginal || m.items.some((i) => i.differsFromOriginal))).toBe(false);
});

// @BR-f05b-thuc-don-chi-tieu-027: về gốc dùng bản chụp lúc chốt (22,5), không lấy số liệu thư viện mới (23)
Then(re('món "([^"]*)" trong thực đơn tính theo Protein ([\\d,]+)'), async function (this: E2EWorld, written: string, protein: string) {
  const f = state(this).foods[written];
  const row = itemRow(this.page, f.name);
  await expect(row.getByTestId('item-protein')).toHaveText(`${(num(protein) * 2).toFixed(1).replace('.', ',')}`); // 200 gram
  const saved = (await readPhase(this)).menu.meals.flatMap((m) => m.items).find((i) => i.foodId === f.id)!;
  expect(saved.per?.protein).toBe(num(protein));
});

// @BR-f05b-thuc-don-chi-tieu-027: chưa có gốc → nút tắt, thực đơn và trạng thái gốc không đổi
Then(re('thực đơn của phase "([^"]*)" giữ nguyên vì phase chưa có thực đơn gốc'), async function (this: E2EWorld, phaseName: string) {
  expect(state(this).restoreDisabled).toBe(true);
  await expect(restoreButton(this.page)).toBeDisabled();
  const p = await readPhase(this);
  expect(p.name).toBe(phaseName);
  expect(p.originalMenu).toBeNull();
  expect(toBody(p.menu)).toEqual(toBody(state(this).before!));
});
