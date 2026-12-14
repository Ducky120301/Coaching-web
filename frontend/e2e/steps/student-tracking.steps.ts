import { After, Given, Status, Then, When } from '@cucumber/cucumber';
import { BrowserContext, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN_URL, CLIENT_URL } from '../support/env';
import { createExercise, endPhase, saveAndPublish } from '../support/phase-api';
import { E2EWorld } from '../support/world';
import { apiWeekday, vnDate } from '../support/feature-dates';
import { OWN_PASSWORD, adminHeaders, ddMM, unique } from './student-plan.steps';

/**
 * F12 — web học viên: nhật ký buổi tập (HvNhatKy), check-in ngày (HvCheckIn), "Việc còn thiếu" trên Hôm nay (HvHomNay).
 * Compose chạy đồng hồ thật: "hôm nay" của feature (Background "23/11/2026") là hôm nay thật theo giờ Việt Nam; ngày "dd/MM/yyyy" trong câu
 * @web là ngày đó. Phase của Background dời sang bắt đầu hôm nay, giữ khoảng cách giữa các thứ (buổi của thứ bắt đầu phase rơi vào hôm nay).
 * Hai thiết bị = hai BrowserContext riêng (điện thoại 390×844, máy tính 1280×800), mỗi context đăng nhập riêng cùng học viên.
 */
const WEEKDAY_INDEX: Record<string, number> = { 'Hai': 0, 'Ba': 1, 'Tư': 2, 'Năm': 3, 'Sáu': 4, 'Bảy': 5 }; // weekday của API; "Chủ nhật" = 6
const SHORT = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];

export interface PhaseSpec { name: string; start: string; weeks: number; sessions: { weekday: number; name: string }[]; }
interface TrackingState {
  phase?: PhaseSpec;
  /** Tên bài viết trong feature → tên thật (có hậu tố e2e…) trong giáo án. */
  exercises: Record<string, string>;
  /** Buổi dự kiến hôm nay của phase đã dựng. */
  todaySession?: string;
  /** Id phase của Background (đã phát hành). */
  phaseId?: string;
  /** F14: ngày của buổi chưa có nhật ký mà scenario mở (yyyy-MM-dd). */
  logDate?: string;
  /** F14: tên buổi của ngày đó. */
  logSession?: string;
  contexts: BrowserContext[];
  desktop?: Page;
}

const states = new WeakMap<E2EWorld, TrackingState>();
function state(world: E2EWorld): TrackingState {
  let s = states.get(world);
  if (!s) {
    s = { exercises: {}, contexts: [] };
    states.set(world, s);
  }
  return s;
}

// Hook After chạy ngược thứ tự khai báo (hook này trước hook chụp ảnh của world): scenario lỗi thì giữ context để world chụp ảnh từng trang,
// trình duyệt đóng ở AfterAll.
After(async function (this: E2EWorld, { result }) {
  if (result?.status === Status.FAILED) return;
  for (const context of states.get(this)?.contexts ?? []) await context.close().catch(() => undefined);
});

/** "dd/MM/yyyy" → "yyyy-MM-dd". */
const iso = (vn: string) => vn.split('/').reverse().join('-');
/** "72,2" → 72.2 */
const decimal = (vn: string) => Number(vn.replace(',', '.'));
const exerciseName = (world: E2EWorld, name: string) => state(world).exercises[name] ?? name;

/** Một thiết bị mới của học viên đang đăng nhập (context + đăng nhập lại bằng mật khẩu riêng). */
async function openDevice(world: E2EWorld, width: number, height: number): Promise<Page> {
  const context = await world.context.browser()!.newContext({ viewport: { width, height }, reducedMotion: 'reduce' });
  state(world).contexts.push(context);
  const page = await context.newPage();
  world.pages.push(page); // ảnh chụp khi lỗi (hook After của world)
  await page.goto(`${CLIENT_URL}/login`);
  await world.login(page, world.student!.email, OWN_PASSWORD);
  await expect(page).toHaveURL(/\/hom-nay$/);
  return page;
}

/** Từ Hôm nay mở nhật ký buổi hôm nay bằng thẻ "Buổi hôm nay" (link /nhat-ky/{hôm nay}). */
async function openTodayLog(page: Page, sessionName: string): Promise<void> {
  await page.getByRole('link', { name: /^Buổi hôm nay/ }).click();
  await expect(page).toHaveURL(new RegExp(`/nhat-ky/${vnDate()}$`));
  await expect(page.getByRole('heading', { level: 1, name: sessionName, exact: true })).toBeVisible();
}

/** Chọn bài đang ghi: rộng bấm bài trong danh sách; hẹp (danh sách chỉ có bài đã ghi) dùng "Bài tiếp". */
async function selectExercise(page: Page, name: string): Promise<void> {
  const current = page.getByRole('region', { name: 'Bài đang ghi' }).getByRole('heading', { level: 2 });
  await expect(current).not.toBeEmpty();
  const item = page.getByRole('list', { name: 'Bài trong buổi' }).getByRole('button', { name: new RegExp(name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')) });
  for (let i = 0; i < 12 && (await current.textContent())?.trim() !== name; i++) {
    if (await item.count()) await item.click();
    else await page.getByRole('button', { name: 'Bài tiếp', exact: true }).click();
  }
  await expect(current).toHaveText(name);
}

async function studentToken(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${CLIENT_URL}/api/auth/login`,
    { data: { email: world.student!.email, password: OWN_PASSWORD, app: 'client' } });
  expect(res.status()).toBe(200);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Lịch phase của Background (bước "học viên đó có phase … đang chạy từ …") — F09 học viên dựng phase từ đây. */
export function backgroundPhase(world: E2EWorld): PhaseSpec | undefined {
  return states.get(world)?.phase;
}

// ---- Background F12 ----

// Ghi nhớ lịch phase; phase được soạn + phát hành ở bước "buổi … của phase đó có …" (cần nội dung buổi trước khi phát hành)
Given(/^học viên đó có phase "([^"]*)" đang chạy từ "([^"]*)", (\d+) tuần, (.+)$/,
  function (this: E2EWorld, name: string, start: string, weeks: string, schedule: string) {
    const sessions = [...schedule.matchAll(/thứ (Hai|Ba|Tư|Năm|Sáu|Bảy) tập "([^"]*)"/g)].map((m) => ({ weekday: WEEKDAY_INDEX[m[1]], name: m[2] }));
    expect(sessions.length).toBeGreaterThan(0);
    state(this).phase = { name, start: iso(start), weeks: Number(weeks), sessions };
  });

// Phase dựng qua API admin, bắt đầu hôm nay (đồng hồ thật) → Đang chạy; buổi được nêu có đủ số bài, bài đầu đúng chỉ tiêu
Given(/^buổi "([^"]*)" của phase đó có (\d+) bài, bài đầu là "([^"]*)" (\d+) set (\d+)–(\d+) reps$/,
  async function (this: E2EWorld, sessionName: string, count: string, first: string, sets: string, low: string, high: string) {
    const spec = state(this).phase!;
    const headers = await adminHeaders(this);
    const suffix = unique();
    const ids: string[] = [];
    for (let i = 0; i < Number(count); i++) ids.push(await createExercise(this, headers, i === 0 ? `${first} ${suffix}` : `Bài ${i + 1} ${suffix}`));
    state(this).exercises[first] = `${first} ${suffix}`;

    const startDate = vnDate();
    const shift = apiWeekday(startDate) - apiWeekday(spec.start); // dời cả lịch tuần: thứ bắt đầu phase của feature → hôm nay
    const item = (exerciseId: string) => ({ id: null, exerciseId, sets: Number(sets), reps: `${low}-${high}`, rir: null, restSeconds: 120, note: null });
    const sessions = spec.sessions.map((s) => ({
      id: null, name: s.name, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: (s.weekday + shift + 7) % 7,
      exercises: s.name === sessionName ? ids.map(item) : [item(ids[ids.length - 1])],
    }));
    state(this).todaySession = sessions.find((s) => s.weekday === apiWeekday(startDate))?.name;
    const info = { name: spec.name, startDate, weeks: spec.weeks, sessionsPerWeek: sessions.length, goal: null, scheduleNote: null };
    const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${this.student!.id}/phases`, { headers, data: info });
    expect(created.status()).toBe(201);
    const draft = (await created.json()) as { id: string; version: string };
    expect(await saveAndPublish(this, headers, draft, info, sessions)).toBe('Running');
    state(this).phaseId = draft.id;
  });

// ---- Ghi set trên điện thoại, mở máy tính vẫn thấy (@BR-f12-nhat-ky-checkin-011, NFR-f12-nhat-ky-checkin-004) ----

Given('học viên đã ghi set {int} của bài {string} ngày {string} là {int} kg × {int} reps trên điện thoại',
  async function (this: E2EWorld, set: number, exercise: string, _day: string, kg: number, reps: number) {
    const phone = await openDevice(this, 390, 844);
    await openTodayLog(phone, state(this).todaySession!);
    await selectExercise(phone, exerciseName(this, exercise));
    await phone.getByLabel(`Set ${set} kg`, { exact: true }).fill(String(kg));
    await phone.getByLabel(`Set ${set} reps`, { exact: true }).fill(String(reps));
    await phone.getByRole('button', { name: `Đánh dấu set ${set} xong`, exact: true }).click();
    await expect(phone.getByRole('status').filter({ hasText: 'Đã lưu lên máy chủ' })).toBeVisible();
    await expect(phone.getByRole('button', { name: `Đánh dấu set ${set} xong`, exact: true })).toHaveAttribute('aria-pressed', 'true');
  });

When('học viên mở nhật ký buổi {string} hôm nay trên máy tính', async function (this: E2EWorld, sessionName: string) {
  const desktop = await openDevice(this, 1280, 800);
  await openTodayLog(desktop, sessionName);
  state(this).desktop = desktop;
});

Then('học viên thấy set {int} của bài {string} là {int} kg × {int} reps',
  async function (this: E2EWorld, set: number, exercise: string, kg: number, reps: number) {
    const desktop = state(this).desktop!;
    await selectExercise(desktop, exerciseName(this, exercise));
    await expect(desktop.getByLabel(`Set ${set} kg`, { exact: true })).toHaveValue(String(kg));
    await expect(desktop.getByLabel(`Set ${set} reps`, { exact: true })).toHaveValue(String(reps));
  });

// ---- Check-in hôm nay (@BR-f12-nhat-ky-checkin-028, @BR-f12-nhat-ky-checkin-041) ----

Given('học viên đã check-in hôm nay với cân nặng {string} kg', async function (this: E2EWorld, weight: string) {
  const res = await this.page.request.put(`${CLIENT_URL}/api/client/me/check-ins/${vnDate()}`,
    { headers: await studentToken(this), data: { weightKg: decimal(weight) } });
  expect(res.status()).toBe(200);
});

// Học viên mới tạo ở Background chưa check-in ngày nào — không cần dựng gì thêm
Given('học viên chưa check-in hôm nay', function (this: E2EWorld) { /* xem chú thích trên */ });

async function saveCheckInWeight(world: E2EWorld, weight: string): Promise<void> {
  // nút rail "Check-in hôm nay" (và thẻ việc còn thiếu cùng tên khi chưa check-in) đều mở /check-in
  await world.page.getByRole('link', { name: 'Check-in hôm nay' }).first().click();
  await expect(world.page).toHaveURL(/\/check-in$/);
  const kg = world.page.getByLabel('Cân nặng (kg)', { exact: true });
  await expect(kg).toBeEnabled();
  await kg.fill(weight);
  await world.page.getByRole('button', { name: 'Lưu check-in', exact: true }).click();
  await expect(world.page.getByRole('status').filter({ hasText: `Đã lưu check-in ${ddMM(vnDate())} lên máy chủ.` })).toBeVisible();
}

When('học viên sửa cân nặng check-in hôm nay thành {string} kg', async function (this: E2EWorld, weight: string) {
  await saveCheckInWeight(this, weight);
});

When('học viên check-in hôm nay với cân nặng {string} kg', async function (this: E2EWorld, weight: string) {
  await saveCheckInWeight(this, weight);
});

Then('học viên có đúng một check-in hôm nay với cân nặng {string} kg', async function (this: E2EWorld, weight: string) {
  const today = vnDate();
  const [y, m, d] = today.split('-').map(Number);
  const label = `${SHORT[new Date(Date.UTC(y, m - 1, d)).getUTCDay()]} ${ddMM(today)}`;
  const table = this.page.getByRole('region', { name: '7 ngày gần nhất' }).getByRole('table');
  const rows = table.getByRole('row').filter({ has: this.page.getByRole('rowheader', { name: label, exact: true }) });
  await expect(rows).toHaveCount(1);
  await expect(rows.getByRole('cell').first()).toHaveText(weight);
});

Then('việc còn thiếu hôm nay không có check-in hôm nay', async function (this: E2EWorld) {
  await this.page.getByRole('link', { name: 'Hôm nay', exact: true }).first().click();
  await expect(this.page).toHaveURL(/\/hom-nay$/);
  const todos = this.page.getByRole('heading', { level: 2, name: 'Việc còn thiếu', exact: true }).locator('..');
  await expect(todos).toBeVisible();
  await expect(todos.getByRole('link', { name: /Nhật ký buổi/ })).toHaveCount(1); // cột đã tải xong (hôm nay có buổi chưa ghi)
  await expect(todos.getByRole('link', { name: /Check-in hôm nay/ })).toHaveCount(0);
});

// ---- F14 — chỉnh hành vi nhỏ ----

// @BR-f14-chinh-hanh-vi-nho-022: buổi hôm nay Hoàn thành — ghi một set của bài đầu rồi đổi trạng thái qua API client (cần ít nhất một set)
Given('học viên đã hoàn thành buổi {string} hôm nay', async function (this: E2EWorld, sessionName: string) {
  const headers = await studentToken(this);
  const url = `${CLIENT_URL}/api/client/me/session-logs/${vnDate()}`;
  const res = await this.page.request.get(url, { headers });
  expect(res.status()).toBe(200);
  const log = (await res.json()) as { sessionName: string; exercises: { slot: number }[] };
  expect(log.sessionName).toBe(sessionName);
  const slot = log.exercises[0].slot;
  const set = await this.page.request.put(`${url}/exercises/${slot}/sets/1`, { headers, data: { kg: 20, reps: 10 } });
  expect(set.status()).toBe(200);
  const done = await this.page.request.put(`${url}/status`, { headers, data: { status: 'Completed' } });
  expect(done.status()).toBe(200);
  expect(((await done.json()) as { status: string }).status).toBe('Completed');
});

// @BR-f14-chinh-hanh-vi-nho-002: compose chạy đồng hồ thật, API kết thúc phase lấy hôm nay làm ngày kết thúc thực tế (không dựng được "đã kết thúc hôm qua").
// Gần nhất với feature: kết thúc phase của Background (bắt đầu hôm nay, chưa ghi gì) để chương trình không còn phase sống, dựng phase mới bắt đầu
// 3 ngày trước có buổi mỗi ngày (phase Đã kết thúc không tính chồng ngày — PhaseOverlap), phát hành (Đang chạy) rồi kết thúc hôm nay; buổi chưa có
// nhật ký "trước đó" là buổi HÔM QUA của phase vừa kết thúc.
Given('học viên có phase đã kết thúc hôm qua với một buổi chưa có nhật ký trước đó', async function (this: E2EWorld) {
  const s = state(this);
  const headers = await adminHeaders(this);
  await endPhase(this, headers, s.phaseId!);

  const exerciseId = await createExercise(this, headers, `Chest press ${unique()}`);
  const startDate = vnDate(-3);
  const sessions = [0, 1, 2, 3, 4, 5, 6].map((weekday) => ({
    id: null, name: `Buổi ${SHORT[(weekday + 1) % 7]}`, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday,
    exercises: [{ id: null, exerciseId, sets: 3, reps: '8-10', rir: null, restSeconds: 120, note: null }],
  }));
  const info = { name: `Phase cũ ${unique()}`, startDate, weeks: 4, sessionsPerWeek: sessions.length, goal: null, scheduleNote: null };
  const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${this.student!.id}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  const draft = (await created.json()) as { id: string; version: string };
  expect(await saveAndPublish(this, headers, draft, info, sessions)).toBe('Running');
  await endPhase(this, headers, draft.id);

  s.logDate = vnDate(-1);
  s.logSession = sessions.find((x) => x.weekday === apiWeekday(s.logDate!))!.name;
});

When('học viên mở nhật ký của buổi đó', async function (this: E2EWorld) {
  await this.page.goto(`${CLIENT_URL}/nhat-ky/${state(this).logDate}`);
  await expect(this.page.getByRole('heading', { level: 1, name: state(this).logSession!, exact: true })).toBeVisible();
});

// @BR-f14-chinh-hanh-vi-nho-002: lý do riêng "Phase đã kết thúc, không ghi được buổi mới."
Then('học viên thấy {string}', async function (this: E2EWorld, text: string) {
  await expect(this.page.getByText(text, { exact: true })).toBeVisible();
});
