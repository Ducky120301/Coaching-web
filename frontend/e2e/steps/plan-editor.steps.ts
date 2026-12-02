import { Given, Then, When } from '@cucumber/cucumber';
import type { Locator, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/** Thứ viết trong feature → weekday của API (0 = Thứ Hai … 6 = Chủ nhật, @ADR-f05a-phase-buoi-tap-002) + nhãn ô của Soạn phase. */
const DAYS: Record<string, { weekday: number; label: string }> = {
  'thứ Hai': { weekday: 0, label: 'Thứ 2' }, 'thứ Ba': { weekday: 1, label: 'Thứ 3' }, 'thứ Tư': { weekday: 2, label: 'Thứ 4' },
  'thứ Năm': { weekday: 3, label: 'Thứ 5' }, 'thứ Sáu': { weekday: 4, label: 'Thứ 6' }, 'thứ Bảy': { weekday: 5, label: 'Thứ 7' },
  'Chủ nhật': { weekday: 6, label: 'Chủ nhật' },
};
const DAY = '(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)';
const re = (pattern: string) => new RegExp(`^${pattern}$`);

interface ApiExercise { name: string; rir: string; rpe: string; }
interface ApiSession { name: string; weekday: number | null; exercises: ApiExercise[]; }
interface ApiPhase { id: string; name: string; version: string; sessions: ApiSession[]; }
interface Category { id: string; name: string; }

const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
/** "1–2" (hiển thị) → "1-2" (mã API). */
const code = (shown: string) => shown.replace('–', '-');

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

/** Tạo học viên (email duy nhất) + phase nháp, rồi lưu buổi/bài qua PUT (dữ liệu có sẵn của Given). */
async function givenPhase(world: E2EWorld, fullName: string, phaseName: string, sessions: unknown[]): Promise<void> {
  const headers = await authHeaders(world);
  const student = await world.page.request.post(`${ADMIN_URL}/api/admin/students`, {
    headers, data: { fullName, email: `quan.pham+${unique()}@example.com` },
  });
  expect(student.status()).toBe(201);
  const { id: studentId } = (await student.json()) as { id: string };
  const info = { name: phaseName, startDate: todayVn(), weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  const phase = (await created.json()) as ApiPhase;
  const saved = await world.page.request.put(`${ADMIN_URL}/api/admin/phases/${phase.id}`, {
    headers, data: { ...info, sessions, version: phase.version },
  });
  expect(saved.status()).toBe(200);
  world.plan = { studentId, phaseId: phase.id, phaseName };
}

async function readPhase(world: E2EWorld): Promise<ApiPhase> {
  const res = await world.page.request.get(`${ADMIN_URL}/api/admin/phases/${world.plan!.phaseId}`, { headers: await authHeaders(world) });
  expect(res.ok()).toBe(true);
  return (await res.json()) as ApiPhase;
}

/** Bài mới trong thư viện coach (tên có hậu tố), trả id. */
async function createExercise(world: E2EWorld, written: string): Promise<string> {
  const headers = await authHeaders(world);
  const cats = await world.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
  expect(cats.ok()).toBe(true);
  const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
  const pick = (list: Category[], name: string) => {
    const found = list.find((c) => c.name === name);
    if (!found) throw new Error(`Danh mục không có "${name}"`);
    return found.id;
  };
  const name = `${written} ${unique()}`;
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
    headers, data: { name, muscleGroupId: pick(muscleGroups, 'Đùi trước'), equipmentId: pick(equipment, 'Machine') },
  });
  expect(res.status()).toBe(201);
  world.planExercises[written] = name;
  return ((await res.json()) as { id: string }).id;
}

/** Mở Soạn phase của scenario, sang tab "Lịch và buổi tập". */
async function openSchedule(world: E2EWorld): Promise<Page> {
  const { studentId, phaseId, phaseName } = world.plan!;
  const page = world.page;
  await page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an/${phaseId}`);
  await expect(page.getByRole('heading', { level: 1, name: `Soạn ${phaseName}`, exact: true })).toBeVisible();
  const tab = page.getByRole('tab', { name: 'Lịch và buổi tập', exact: true });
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

const daySelect = (page: Page, day: string) => page.getByLabel(`Buổi tập ${DAYS[day].label}`, { exact: true });
const checked = (select: Locator) => select.locator('option:checked');

/** Dòng bảng bài có ô "Bài tập …" đang chọn đúng tên bài thật. */
function exerciseRow(page: Page, realName: string): Locator {
  return page.locator('tbody tr').filter({
    has: page.locator('select[aria-label^="Bài tập "]', { has: page.locator('option:checked', { hasText: realName }) }),
  });
}

/** Ô select ở cột có tiêu đề `header` của dòng bài (tìm theo cột, không phụ thuộc aria-label của ô). */
async function cellSelect(page: Page, row: Locator, header: string): Promise<Locator> {
  const headers = (await page.locator('thead th').allTextContents()).map((t) => t.trim());
  const index = headers.indexOf(header);
  if (index < 0) throw new Error(`Bảng bài không có cột "${header}" (có: ${headers.join(', ')})`);
  return row.locator('td').nth(index).locator('select');
}

// @BR-f05a-phase-buoi-tap-015
Given(re(`học viên "([^"]*)" có phase nháp "([^"]*)" với buổi "([^"]*)" vào ${DAY}`),
  async function (this: E2EWorld, fullName: string, phaseName: string, session: string, day: string) {
    await givenPhase(this, fullName, phaseName, [{
      id: null, name: session, type: session.toUpperCase(), muscleGroups: null, durationMinutes: null, note: null,
      weekday: DAYS[day].weekday, exercises: [],
    }]);
  });

// @BR-f05a-phase-buoi-tap-015: chọn buổi ở ô thứ mới → ô thứ cũ thành OFF, rồi Lưu nháp
When(re(`coach xếp buổi "([^"]*)" sang ${DAY}`), async function (this: E2EWorld, session: string, day: string) {
  const page = await openSchedule(this);
  const select = daySelect(page, day);
  const labels = (await select.locator('option').allTextContents()).map((t) => t.trim());
  const label = labels.find((l) => l !== 'OFF' && l.toLowerCase().includes(session.toLowerCase()));
  if (!label) throw new Error(`Ô ${day} không có buổi "${session}" (có: ${labels.join(', ')})`);
  await select.selectOption({ label });
  await saveDraft(this);
});

// @BR-f05a-phase-buoi-tap-015
Then(re(`${DAY} của phase "([^"]*)" là buổi "([^"]*)"`), async function (this: E2EWorld, day: string, phaseName: string, session: string) {
  const shown = (await checked(daySelect(this.page, day)).textContent())?.trim().toLowerCase() ?? '';
  expect(shown).toContain(session.toLowerCase());
  const phase = await readPhase(this);
  expect(phase.name).toBe(phaseName);
  expect(phase.sessions.filter((s) => s.weekday === DAYS[day].weekday).map((s) => s.name)).toEqual([session]);
});

// @BR-f05a-phase-buoi-tap-015
Then(re(`${DAY} của phase "([^"]*)" là ngày nghỉ`), async function (this: E2EWorld, day: string, phaseName: string) {
  await expect(checked(daySelect(this.page, day))).toHaveText('OFF');
  const phase = await readPhase(this);
  expect(phase.name).toBe(phaseName);
  expect(phase.sessions.filter((s) => s.weekday === DAYS[day].weekday)).toEqual([]);
});

// @BR-f05a-phase-buoi-tap-026 — RIR ban đầu "3" (RPE 7) để mỗi dòng Examples đều đổi giá trị
Given('học viên {string} có phase nháp {string} với bài {string} trong buổi {string}',
  async function (this: E2EWorld, fullName: string, phaseName: string, exercise: string, session: string) {
    const exerciseId = await createExercise(this, exercise);
    await givenPhase(this, fullName, phaseName, [{
      id: null, name: session, type: session.toUpperCase(), muscleGroups: null, durationMinutes: null, note: null, weekday: 2,
      exercises: [{ id: null, exerciseId, sets: 3, reps: '8-10', rir: '3', rpe: null, restSeconds: 120, note: null }],
    }]);
  });

// @BR-f05a-phase-buoi-tap-026: chọn RIR hoặc RPE trên bảng bài của Soạn phase (giá trị hiển thị có gạch ngang "1–2")
When(re('coach đặt (RIR|RPE) của "([^"]*)" là "([^"]*)"'), async function (this: E2EWorld, metric: string, exercise: string, value: string) {
  const page = await openSchedule(this);
  const row = exerciseRow(page, this.planExercises[exercise]);
  await expect(row).toHaveCount(1);
  await (await cellSelect(page, row, metric)).selectOption({ label: value });
});

// @BR-f05a-phase-buoi-tap-026: chỉ số còn lại tự tính trên màn; Lưu nháp thì server giữ đúng cặp
Then('{string} có RIR {string} và RPE {string}', async function (this: E2EWorld, exercise: string, rir: string, rpe: string) {
  const realName = this.planExercises[exercise];
  const row = exerciseRow(this.page, realName);
  await expect(checked(await cellSelect(this.page, row, 'RIR'))).toHaveText(rir);
  await expect(checked(await cellSelect(this.page, row, 'RPE'))).toHaveText(rpe);
  await saveDraft(this);
  const saved = (await readPhase(this)).sessions.flatMap((s) => s.exercises).find((e) => e.name === realName);
  expect(saved).toMatchObject({ rir: code(rir), rpe: code(rpe) });
});
