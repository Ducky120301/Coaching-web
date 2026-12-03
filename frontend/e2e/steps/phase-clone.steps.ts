import { Given, Then, When } from '@cucumber/cucumber';
import type { Locator, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/**
 * F05c — Nhân bản phase (@ADR-f05c-nhan-ban-phase-009). DB compose giữ dữ liệu giữa các lần chạy và panel chỉ hiện 50 dòng đầu
 * (sắp ngày bắt đầu giảm dần): phase nguồn của scenario luôn bắt đầu sau mọi phase đang có, và mọi kiểm tra theo Id của scenario.
 */
const re = (pattern: string) => new RegExp(`^${pattern}$`);
const SEARCH = '/api/admin/phases';

interface SearchRow { phaseId: string; startDate: string; }
interface ListRow { id: string; name: string; startDate: string; status: string; }

// Chép từ plan-editor.steps.ts (hàm private của module F05a).
const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Ngày nghiệp vụ hôm nay theo giờ Việt Nam (UTC+7), dạng yyyy-MM-dd. */
function todayVn(): string {
  return new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
}

function addDays(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** "08/12/2026" → "2026-12-08". */
function isoOf(shown: string): string {
  const [day, month, year] = shown.split('/');
  return `${year}-${month}-${day}`;
}

/** Học viên của scenario (tạo một lần, email duy nhất); học viên mới tạo luôn Đang coaching. */
async function ensureStudent(world: E2EWorld, fullName: string): Promise<string> {
  const known = world.cloneStudents[fullName];
  if (known) return known;
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/students`, {
    headers: await authHeaders(world), data: { fullName, email: `clone+${unique()}@example.com` },
  });
  expect(res.status()).toBe(201);
  const { id } = (await res.json()) as { id: string };
  world.cloneStudents[fullName] = id;
  return id;
}

/** Ngày bắt đầu lớn nhất trong kết quả tìm (đứng đầu vì sắp giảm dần) + 7 ngày; chưa có phase nào thì hôm nay. */
async function nextTopStart(world: E2EWorld, headers: Record<string, string>): Promise<string> {
  const res = await world.page.request.get(`${ADMIN_URL}${SEARCH}`, { headers });
  expect(res.ok()).toBe(true);
  const rows = (await res.json()) as SearchRow[];
  return rows.length ? addDays(rows[0].startDate, 7) : todayVn();
}

async function givenDrafts(world: E2EWorld, fullName: string, phaseNames: string[]): Promise<void> {
  const studentId = await ensureStudent(world, fullName);
  const headers = await authHeaders(world);
  for (const name of phaseNames) {
    const startDate = await nextTopStart(world, headers);
    const res = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, {
      headers, data: { name, startDate, weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null },
    });
    expect(res.status()).toBe(201);
    world.clonePhases[`${fullName}|${name}`] = ((await res.json()) as { id: string }).id;
  }
}

const panelOf = (page: Page): Locator => page.getByRole('region', { name: 'Nhân bản phase cũ', exact: true });
const optionOf = (panel: Locator, phaseId: string): Locator => panel.locator(`[role="option"][data-phase-id="${phaseId}"]`);

/** Mở màn Giáo án của học viên đích, bấm "Nhân bản phase cũ", chờ lần tìm đầu (từ khoá trống). */
async function openClonePanel(world: E2EWorld, targetName: string): Promise<Locator> {
  const page = world.page;
  await page.goto(`${ADMIN_URL}/hoc-vien/${world.cloneStudents[targetName]}/giao-an`);
  await expect(page.getByRole('heading', { level: 1, name: 'Giáo án', exact: true })).toBeVisible();
  const [res] = await Promise.all([
    page.waitForResponse((r) => r.request().method() === 'GET' && new URL(r.url()).pathname === SEARCH),
    page.getByRole('button', { name: 'Nhân bản phase cũ', exact: true }).click(),
  ]);
  expect(res.status()).toBe(200);
  const panel = panelOf(page);
  await expect(panel).toBeVisible();
  return panel;
}

/** Gõ từ khoá và chờ đúng phản hồi của từ khoá đó (sau debounce 300 ms) — không ngủ cố định. */
async function search(world: E2EWorld, panel: Locator, keyword: string): Promise<void> {
  const [res] = await Promise.all([
    world.page.waitForResponse((r) => {
      const url = new URL(r.url());
      return r.request().method() === 'GET' && url.pathname === SEARCH && url.searchParams.get('q') === keyword.trim();
    }),
    panel.getByRole('searchbox', { name: 'Tìm theo tên phase hoặc tên học viên', exact: true }).fill(keyword),
  ]);
  expect(res.status()).toBe(200);
}

// @BR-f05c-nhan-ban-phase-003 (Given)
Given('học viên {string} có phase nháp {string} và phase nháp {string}',
  async function (this: E2EWorld, fullName: string, first: string, second: string) {
    await givenDrafts(this, fullName, [first, second]);
  });

// @BR-f05c-nhan-ban-phase-005 (Given — phase nguồn)
Given('học viên {string} có phase nháp {string}', async function (this: E2EWorld, fullName: string, phaseName: string) {
  await givenDrafts(this, fullName, [phaseName]);
});

// @BR-f05c-nhan-ban-phase-005 (Given — học viên đích)
Given('học viên {string} đang coaching', async function (this: E2EWorld, fullName: string) {
  const id = await ensureStudent(this, fullName);
  const res = await this.page.request.get(`${ADMIN_URL}/api/admin/students/${id}`, { headers: await authHeaders(this) });
  expect(res.ok()).toBe(true);
  expect(((await res.json()) as { coachingStatus: string }).coachingStatus).toBe('Active');
});

// @BR-f05c-nhan-ban-phase-003: panel mở trên màn Giáo án của học viên vừa tạo trong scenario
When('coach tìm phase để nhân bản với từ khoá {string}', async function (this: E2EWorld, keyword: string) {
  const target = Object.keys(this.cloneStudents).at(-1);
  if (!target) throw new Error('Scenario chưa tạo học viên nào.');
  const panel = await openClonePanel(this, target);
  await search(this, panel, keyword);
});

// @BR-f05c-nhan-ban-phase-003: cả hai phase của scenario có trong listbox "Phase nguồn", mỗi dòng có tên phase và tên học viên
Then('kết quả tìm có cả hai phase {string} và {string} của học viên {string}',
  async function (this: E2EWorld, first: string, second: string, fullName: string) {
    const listbox = panelOf(this.page).getByRole('listbox', { name: 'Phase nguồn', exact: true });
    for (const phaseName of [first, second]) {
      const option = optionOf(listbox, this.clonePhases[`${fullName}|${phaseName}`]);
      await expect(option).toBeVisible();
      await expect(option.locator('.pname')).toHaveText(phaseName);
      await expect(option.locator('.meta')).toContainText(`${fullName} · `);
    }
  });

// @BR-f05c-nhan-ban-phase-005 @ADR-f05c-nhan-ban-phase-009: tìm theo tên phase, chọn đúng phase nguồn của scenario, nhập ngày, Nhân bản
When(re('coach nhân bản phase "([^"]*)" của học viên "([^"]*)" cho học viên "([^"]*)", bắt đầu (\\d\\d/\\d\\d/\\d{4})'),
  async function (this: E2EWorld, phaseName: string, sourceName: string, targetName: string, date: string) {
    const panel = await openClonePanel(this, targetName);
    await search(this, panel, phaseName);
    const option = optionOf(panel, this.clonePhases[`${sourceName}|${phaseName}`]);
    await option.click();
    await expect(option).toHaveAttribute('aria-selected', 'true');
    await panel.getByLabel('Ngày bắt đầu', { exact: true }).fill(isoOf(date));
    await expect(panel.getByText(/^Phase nháp mới: /)).toBeVisible();
    const path = `/api/admin/students/${this.cloneStudents[targetName]}/phases/clone`;
    const [res] = await Promise.all([
      this.page.waitForResponse((r) => r.request().method() === 'POST' && new URL(r.url()).pathname === path),
      panel.getByRole('button', { name: 'Nhân bản', exact: true }).click(),
    ]);
    expect(res.status()).toBe(201);
    this.clonePhases[`${targetName}|${phaseName}`] = ((await res.json()) as { id: string }).id;
  });

// @BR-f05c-nhan-ban-phase-005: mở trình soạn phase nháp mới của học viên đích; API xác nhận Nháp, đúng tên, đúng ngày bắt đầu
Then(re('học viên "([^"]*)" có phase nháp "([^"]*)" bắt đầu (\\d\\d/\\d\\d/\\d{4})'),
  async function (this: E2EWorld, fullName: string, phaseName: string, date: string) {
    const studentId = this.cloneStudents[fullName];
    const phaseId = this.clonePhases[`${fullName}|${phaseName}`];
    await expect(this.page).toHaveURL(new RegExp(`/hoc-vien/${studentId}/giao-an/${phaseId}$`));
    await expect(this.page.getByRole('heading', { level: 1, name: `Soạn ${phaseName}`, exact: true })).toBeVisible();
    const res = await this.page.request.get(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers: await authHeaders(this) });
    expect(res.ok()).toBe(true);
    const row = ((await res.json()) as ListRow[]).find((p) => p.id === phaseId);
    expect(row).toMatchObject({ name: phaseName, status: 'Draft', startDate: isoOf(date) });
  });
