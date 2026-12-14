import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN_URL, CLIENT_URL } from '../support/env';
import { shiftFeatureDate, shiftText } from '../support/feature-dates';
import { PhaseInfo, createSetsVersion, fillPublishablePhase } from '../support/phase-api';
import { E2EWorld } from '../support/world';
import { adminHeaders, unique } from './student-plan.steps';

/**
 * F13 — Tiến độ học viên (HvTienDo, `/tien-do`), 6 scenario @web. Compose chạy đồng hồ thật: "hôm nay" của feature (23/11/2026) là hôm nay thật,
 * mọi ngày feature dời cùng khoảng (feature-dates). Phase dựng qua API admin, tên phase / bài có hậu tố duy nhất vì DB compose giữ dữ liệu.
 * Phase phát hành được có một buổi với bài "Machine shoulder press" 3 set (bài của prototype) — bước phiên bản đổi số set bài đó.
 * @BR-f13-tien-do-hoc-vien-005 @BR-f13-tien-do-hoc-vien-008 @BR-f13-tien-do-hoc-vien-009 @BR-f13-tien-do-hoc-vien-010
 * @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018
 */
const EXERCISE = 'Machine shoulder press';
const EXERCISE_SETS = 3;

/** Tên viết trong feature (phase, bài) → tên thật; phase → id; phase → tên thật bài của phase đó (mỗi phase một bài riêng). */
interface ProgressState { names: Record<string, string>; phaseIds: Record<string, string>; exercises: Record<string, string>; }
const states = new WeakMap<E2EWorld, ProgressState>();
const state = (w: E2EWorld) => {
  if (!states.has(w)) states.set(w, { names: {}, phaseIds: {}, exercises: {} });
  return states.get(w)!;
};
const re = (s: string) => new RegExp(`^${s}$`);
/** Câu feature → câu thật: tên phase / bài thêm hậu tố, ngày dời. */
const realText = (w: E2EWorld, text: string) =>
  shiftText(Object.entries(state(w).names).reduce((t, [feature, real]) => t.split(feature).join(real), text));

async function createDraft(world: E2EWorld, headers: Record<string, string>, featureName: string, featureStart: string, weeks: number) {
  const info: PhaseInfo = { name: `${featureName} ${unique()}`, startDate: shiftFeatureDate(featureStart), weeks, sessionsPerWeek: 1, goal: null, scheduleNote: null };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${world.student!.id}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  const draft = (await created.json()) as { id: string; version: string };
  state(world).names[featureName] = info.name;
  state(world).phaseIds[featureName] = draft.id;
  return { draft, info };
}

/** Phase của học viên đang đăng nhập, phát hành: ngày bắt đầu đã qua → Đang chạy, tương lai → Đã lên lịch. */
async function publishPhase(world: E2EWorld, featureName: string, featureStart: string, weeks: number, expected: 'Running' | 'Scheduled') {
  const headers = await adminHeaders(world);
  const { draft, info } = await createDraft(world, headers, featureName, featureStart, weeks);
  const exercise = `${EXERCISE} ${unique()}`;
  expect(await fillPublishablePhase(world, headers, draft, info, exercise, EXERCISE_SETS)).toBe(expected);
  state(world).exercises[featureName] = exercise;
  state(world).names[EXERCISE] = exercise;
}

Given(re('học viên đó có phase "([^"]*)" đang chạy từ "([^"]*)", (\\d+) tuần'), async function (this: E2EWorld, n: string, start: string, weeks: string) {
  await publishPhase(this, n, start, Number(weeks), 'Running');
});

Given(re('học viên đó có phase "([^"]*)" đã lên lịch bắt đầu "([^"]*)"'), async function (this: E2EWorld, n: string, start: string) {
  await publishPhase(this, n, start, 4, 'Scheduled');
});

Given(re('học viên đó chỉ có phase nháp "([^"]*)"'), async function (this: E2EWorld, n: string) {
  await createDraft(this, await adminHeaders(this), n, '08/12/2026', 4);
});

// Phiên bản tạo hôm nay thật (ngày tạo của feature = "hôm nay" của feature); hiệu lực dời như mọi ngày feature — API phiên bản F06b
Given(re('coach đã tạo phiên bản giáo án của phase "([^"]*)" ngày "([^"]*)" hiệu lực từ "([^"]*)", đổi "([^"]*)" từ (\\d+) lên (\\d+) set'),
  async function (this: E2EWorld, n: string, _createdOn: string, effective: string, exercise: string, from: string, to: string) {
    const real = exercise === EXERCISE ? state(this).exercises[n] : undefined;
    if (!real) throw new Error(`Phase "${n}" chưa có bài "${exercise}" (phase phát hành được chỉ có "${EXERCISE}")`);
    state(this).names[EXERCISE] = real; // câu feature nhắc bài → bài của phase vừa có phiên bản
    await createSetsVersion(this, await adminHeaders(this), state(this).phaseIds[n], shiftFeatureDate(effective), real, Number(from), Number(to), 'Kịch bản F13');
  });

When('học viên xem trang tiến độ', async function (this: E2EWorld) {
  await this.page.goto(`${CLIENT_URL}/tien-do`);
  await expect(this.page.getByRole('heading', { level: 1, name: 'Tiến độ', exact: true })).toBeVisible();
});

const phaseCard = (w: E2EWorld, n: string) =>
  w.page.getByRole('list', { name: 'Các phase' }).getByRole('listitem').filter({ hasText: state(w).names[n] });

// @BR-f13-tien-do-hoc-vien-005
Then(re('phase "([^"]*)" được nêu là "([^"]*)", "([^"]*)"'), async function (this: E2EWorld, n: string, range: string, status: string) {
  const card = phaseCard(this, n);
  await expect(card).toBeVisible();
  await expect(card).toContainText(shiftText(range));
  await expect(card).toContainText(status);
});

// @BR-f13-tien-do-hoc-vien-008
Then(re('phase "([^"]*)" được nêu là "([^"]*)"'), async function (this: E2EWorld, n: string, line: string) {
  const card = phaseCard(this, n);
  await expect(card).toBeVisible();
  await expect(card).toContainText(shiftText(line));
});

// @BR-f13-tien-do-hoc-vien-009
Then(re('danh sách phase của học viên trống và học viên thấy "([^"]*)"'), async function (this: E2EWorld, text: string) {
  await expect(this.page.getByText(text, { exact: true })).toBeVisible();
  await expect(this.page.getByRole('list', { name: 'Các phase' })).toHaveCount(0);
});

// @BR-f13-tien-do-hoc-vien-010
Then(re('biểu đồ trung bình theo tuần lần lượt có (.+)'), async function (this: E2EWorld, labels: string) {
  const expected = [...labels.matchAll(/"([^"]*)"/g)].map((m) => m[1]);
  const section = this.page.getByRole('region', { name: 'Trung bình theo tuần' });
  await expect(section.locator('.lbl span')).toHaveText(expected);
});

// @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018: tên phase / bài thật (có hậu tố), ngày dời
Then(re('thay đổi giáo án có mốc "([^"]*)" với "([^"]*)"'), async function (this: E2EWorld, date: string, line: string) {
  const item = this.page.getByRole('region', { name: 'Thay đổi giáo án' }).getByRole('listitem').filter({ hasText: shiftText(date) });
  await expect(item).toHaveCount(1);
  await expect(item.locator('span').nth(1)).toHaveText(realText(this, line));
});

// @BR-f13-tien-do-hoc-vien-018: mốc phát hành không có dòng ngày coach (prototype "Coach phát hành dd/MM." bỏ)
Then('mốc phát hành không nêu ngày coach phát hành', async function (this: E2EWorld) {
  const section = this.page.getByRole('region', { name: 'Thay đổi giáo án' });
  await expect(section.getByRole('listitem').first()).toBeVisible();
  await expect(section).not.toContainText('Coach phát hành');
  await expect(section).not.toContainText('Coach sửa');
});
